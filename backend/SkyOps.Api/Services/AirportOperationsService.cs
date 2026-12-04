using SkyOps.Api.Models;

namespace SkyOps.Api.Services;

public sealed class AirportOperationsService(MachineLearningService models)
{
    private static readonly string[] Terminals = ["T1", "T2", "T3"];
    private readonly IReadOnlyList<FlightRecord> _flights = CreateFlights(DateTimeOffset.UtcNow);
    private readonly IReadOnlyList<FleetAsset> _fleet = CreateFleet();

    public AirportDashboard GetDashboard()
    {
        var flights = GetFlights();
        var crowd = GetCrowdForecast();
        var fuel = GetFuelRecommendations();
        var maintenance = GetMaintenancePredictions();
        var delayedFlights = flights.Count(flight => flight.EstimatedDelayMinutes > 10);
        var onTimePercent = (flights.Count - delayedFlights) * 100d / flights.Count;
        var peakOccupancy = crowd.Max(point => point.OccupancyPercent);
        var fuelSavingsKg = fuel.Sum(item => item.EstimatedSavingsKg);
        var watchlist = maintenance.Count(item => item.RiskBand == "High");

        var metrics = new[]
        {
            new MetricCard("Scheduled flights", flights.Count, "today", "Across three terminals", "blue"),
            new MetricCard("On-time outlook", Math.Round(onTimePercent), "%", "Based on current delay signals", "green"),
            new MetricCard("Peak terminal load", Math.Round(peakOccupancy), "%", "Highest predicted occupancy", "amber"),
            new MetricCard("Fuel opportunity", Math.Round(fuelSavingsKg / 1000, 1), "t", "Estimated savings at economy cruise", "green"),
            new MetricCard("Maintenance watchlist", watchlist, "aircraft", "Requires engineering review", "rose")
        };

        return new AirportDashboard(
            DateTimeOffset.UtcNow,
            "SFO",
            metrics,
            flights,
            crowd,
            fuel,
            maintenance,
            models.GetModelHealth());
    }

    public IReadOnlyList<FlightView> GetFlights() =>
        _flights
            .OrderBy(flight => flight.ScheduledDeparture)
            .Select(ToFlightView)
            .ToArray();

    public IReadOnlyList<CrowdForecastPoint> GetCrowdForecast()
    {
        var now = DateTimeOffset.UtcNow;
        var firstHour = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        var forecast = new List<CrowdForecastPoint>(24);

        for (var offset = 0; offset < 8; offset++)
        {
            var hour = firstHour.AddHours(offset);
            foreach (var terminal in Terminals)
            {
                var windowFlights = _flights
                    .Where(flight =>
                        flight.Terminal == terminal &&
                        flight.ScheduledDeparture >= hour &&
                        flight.ScheduledDeparture < hour.AddHours(1))
                    .ToArray();
                var basePassengers = terminal switch
                {
                    "T1" => 390,
                    "T2" => 310,
                    _ => 265
                };
                var peakMultiplier = hour.Hour is >= 6 and <= 9 or >= 16 and <= 19 ? 1.18 : 1;
                var passengerCount = (int)Math.Round(
                    (basePassengers + windowFlights.Sum(flight => flight.Passengers)) * peakMultiplier);
                var delayedCount = windowFlights.Count(flight => flight.EstimatedDelayMinutes > 10);
                var occupancy = models.PredictCrowd(terminal, hour, passengerCount, delayedCount);
                var riskBand = occupancy >= 76 ? "High" : occupancy >= 56 ? "Elevated" : "Normal";

                forecast.Add(new CrowdForecastPoint(
                    hour,
                    terminal,
                    passengerCount,
                    Math.Round(occupancy, 1),
                    riskBand));
            }
        }

        return forecast;
    }

    public IReadOnlyList<FuelRecommendation> GetFuelRecommendations() =>
        _flights
            .Where(flight => flight.Direction == "Departure")
            .Select(flight =>
            {
                var baseline = models.PredictFuelKg(
                    flight.AircraftType,
                    flight.DistanceKm,
                    flight.PayloadKg,
                    flight.HeadwindKph,
                    cruiseSpeedKph: 845);
                var recommended = models.PredictFuelKg(
                    flight.AircraftType,
                    flight.DistanceKm,
                    flight.PayloadKg,
                    flight.HeadwindKph,
                    cruiseSpeedKph: 805);
                var savings = Math.Max(0, baseline - recommended);

                return new FuelRecommendation(
                    flight.FlightNumber,
                    flight.AircraftType,
                    flight.DistanceKm,
                    Math.Round(baseline),
                    Math.Round(recommended),
                    Math.Round(savings),
                    Math.Round(savings * 3.16),
                    "Review an economy-cruise profile with flight planning before release.");
            })
            .ToArray();

    public IReadOnlyList<MaintenancePrediction> GetMaintenancePredictions() =>
        _fleet
            .Select(asset =>
            {
                var risk = models.PredictMaintenanceRisk(
                    asset.AircraftType,
                    asset.HoursSinceService,
                    asset.LandingCycles,
                    asset.VibrationIndex,
                    asset.OilTemperatureC);
                var riskBand = risk >= 0.62 ? "High" : risk >= 0.34 ? "Monitor" : "Normal";
                var action = riskBand switch
                {
                    "High" => "Prioritize an engineering inspection before the next long-haul rotation.",
                    "Monitor" => "Review telemetry at the next planned maintenance window.",
                    _ => "Continue routine monitoring; no additional action is indicated."
                };

                return new MaintenancePrediction(
                    asset.AircraftId,
                    asset.AircraftType,
                    Math.Round(risk * 100, 1),
                    riskBand,
                    asset.HoursSinceService,
                    asset.LandingCycles,
                    action);
            })
            .OrderByDescending(asset => asset.FailureRiskPercent)
            .ToArray();

    public ScheduleOptimizationResult OptimizeSchedule()
    {
        var ordered = _flights.OrderBy(flight => flight.ScheduledDeparture).ToArray();
        var baselineConflicts = CountRunwayConflicts(ordered.Select(flight => flight.ScheduledDeparture));
        var selectedTimes = new List<DateTimeOffset>();
        var recommendations = new List<ScheduleRecommendation>(ordered.Length);
        var now = DateTimeOffset.UtcNow;

        foreach (var flight in ordered)
        {
            var candidates = Enumerable.Range(-4, 9)
                .Select(step => flight.ScheduledDeparture.AddMinutes(step * 5))
                .Where(candidate => candidate >= now)
                .ToArray();
            if (candidates.Length == 0)
            {
                candidates = [flight.ScheduledDeparture];
            }

            var best = candidates
                .Select(candidate =>
                {
                    var runwayConflict = selectedTimes.Any(time => Math.Abs((candidate - time).TotalMinutes) < 12);
                    var delayPenalty = flight.EstimatedDelayMinutes > 10 ? flight.EstimatedDelayMinutes * 0.25 : 0;
                    var occupancy = models.PredictCrowd(
                        flight.Terminal,
                        candidate,
                        flight.Passengers,
                        flight.EstimatedDelayMinutes > 10 ? 1 : 0);
                    var shiftPenalty = Math.Abs((candidate - flight.ScheduledDeparture).TotalMinutes) * 0.42;
                    var score = occupancy * 0.22 + shiftPenalty + delayPenalty + (runwayConflict ? 35 : 0);
                    return (Time: candidate, Occupancy: occupancy, Score: score);
                })
                .OrderBy(candidate => candidate.Score)
                .First();

            selectedTimes.Add(best.Time);
            var shiftMinutes = (int)Math.Round((best.Time - flight.ScheduledDeparture).TotalMinutes);
            recommendations.Add(new ScheduleRecommendation(
                flight.FlightNumber,
                flight.Terminal,
                flight.ScheduledDeparture,
                best.Time,
                shiftMinutes,
                Math.Round(best.Occupancy, 1),
                shiftMinutes == 0
                    ? "Keep the published slot; no lower-cost alternative was found."
                    : "Candidate slot balances terminal occupancy, existing delay, and runway spacing."));
        }

        var conflictsAfter = CountRunwayConflicts(selectedTimes);
        return new ScheduleOptimizationResult(
            DateTimeOffset.UtcNow,
            recommendations.OrderBy(item => item.RecommendedTime).ToArray(),
            recommendations.Count(item => item.ShiftMinutes != 0),
            Math.Max(0, baselineConflicts - conflictsAfter),
            "Advisory plan only. Review operational constraints and approve changes through airport control.");
    }

    private static int CountRunwayConflicts(IEnumerable<DateTimeOffset> times)
    {
        var ordered = times.OrderBy(time => time).ToArray();
        var conflicts = 0;
        for (var index = 1; index < ordered.Length; index++)
        {
            if ((ordered[index] - ordered[index - 1]).TotalMinutes < 12)
            {
                conflicts++;
            }
        }

        return conflicts;
    }

    private static FlightView ToFlightView(FlightRecord flight)
    {
        var minutesUntilDeparture = (flight.ScheduledDeparture - DateTimeOffset.UtcNow).TotalMinutes;
        var status = flight.EstimatedDelayMinutes > 10
            ? "Delayed"
            : minutesUntilDeparture <= 35
                ? "Boarding"
                : flight.Direction == "Arrival" ? "Inbound" : "On time";

        return new FlightView(
            flight.FlightNumber,
            flight.Airline,
            flight.Route,
            flight.Direction,
            flight.ScheduledDeparture,
            flight.EstimatedDelayMinutes,
            flight.Passengers,
            flight.Terminal,
            flight.Gate,
            flight.AircraftId,
            flight.AircraftType,
            status);
    }

    private static IReadOnlyList<FlightRecord> CreateFlights(DateTimeOffset now)
    {
        var start = now.AddMinutes(18);
        return
        [
            new("SW218", "SkyWay", "SFO -> LAX", "Departure", start, 8, 142, "T1", "A08", "N-SW218", "A320", 543, 14300, 12),
            new("PA902", "Pacific Air", "SFO -> JFK", "Departure", start.AddMinutes(28), 4, 218, "T2", "B12", "N-PA902", "B787", 4150, 38200, 24),
            new("NS411", "Northstar", "SFO -> SEA", "Departure", start.AddMinutes(51), 21, 156, "T1", "A04", "N-NS411", "B737", 1093, 17400, 18),
            new("AL524", "Alpine Air", "SFO -> DEN", "Departure", start.AddMinutes(74), 6, 174, "T3", "C06", "N-AL524", "A321", 1550, 19600, 9),
            new("PA337", "Pacific Air", "SFO -> HNL", "Departure", start.AddMinutes(93), 15, 191, "T2", "B07", "N-PA337", "A321", 3855, 24100, 22),
            new("AT180", "Atlas", "SFO -> LHR", "Departure", start.AddMinutes(126), 3, 286, "T3", "C12", "N-AT180", "A350", 8615, 46200, 31),
            new("SW108", "SkyWay", "SFO -> ORD", "Departure", start.AddMinutes(158), 12, 202, "T1", "A18", "N-SW108", "B787", 2975, 34100, 16),
            new("AL250", "Alpine Air", "SFO -> PDX", "Departure", start.AddMinutes(190), 0, 118, "T2", "B03", "N-AL250", "A320", 885, 12200, 11),
            new("NS900", "Northstar", "SFO -> SAN", "Departure", start.AddMinutes(223), 19, 146, "T3", "C09", "N-NS900", "B737", 719, 15800, 14),
            new("PA901", "Pacific Air", "JFK -> SFO", "Arrival", start.AddMinutes(14), 0, 207, "T2", "B04", "N-PA901", "B787", 4150, 36100, 20),
            new("SW331", "SkyWay", "SEA -> SFO", "Arrival", start.AddMinutes(68), 7, 139, "T1", "A02", "N-SW331", "A320", 1093, 15100, 13),
            new("AT109", "Atlas", "LAX -> SFO", "Arrival", start.AddMinutes(112), 0, 161, "T3", "C02", "N-AT109", "A321", 543, 18200, 8)
        ];
    }

    private static IReadOnlyList<FleetAsset> CreateFleet() =>
    [
        new("N-SW218", "A320", 5200, 1760, 0.91f, 99),
        new("N-PA902", "B787", 6800, 2410, 1.52f, 104),
        new("N-NS411", "B737", 7500, 2950, 1.88f, 108),
        new("N-AL524", "A321", 3400, 1190, 0.72f, 89),
        new("N-PA337", "A321", 6100, 2070, 1.31f, 101),
        new("N-AT180", "A350", 2750, 980, 0.64f, 82),
        new("N-SW108", "B787", 7900, 3100, 2.12f, 110),
        new("N-AL250", "A320", 2250, 860, 0.55f, 78)
    ];

    private sealed record FleetAsset(
        string AircraftId,
        string AircraftType,
        int HoursSinceService,
        int LandingCycles,
        float VibrationIndex,
        float OilTemperatureC);
}
