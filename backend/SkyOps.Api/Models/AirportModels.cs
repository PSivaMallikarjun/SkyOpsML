namespace SkyOps.Api.Models;

public sealed record FlightRecord(
    string FlightNumber,
    string Airline,
    string Route,
    string Direction,
    DateTimeOffset ScheduledDeparture,
    int EstimatedDelayMinutes,
    int Passengers,
    string Terminal,
    string Gate,
    string AircraftId,
    string AircraftType,
    double DistanceKm,
    double PayloadKg,
    float HeadwindKph);

public sealed record FlightView(
    string FlightNumber,
    string Airline,
    string Route,
    string Direction,
    DateTimeOffset ScheduledDeparture,
    int EstimatedDelayMinutes,
    int Passengers,
    string Terminal,
    string Gate,
    string AircraftId,
    string AircraftType,
    string Status);

public sealed record MetricCard(
    string Label,
    double Value,
    string Unit,
    string Detail,
    string Tone);

public sealed record CrowdForecastPoint(
    DateTimeOffset Time,
    string Terminal,
    int PredictedPassengers,
    double OccupancyPercent,
    string RiskBand);

public sealed record ScheduleRecommendation(
    string FlightNumber,
    string Terminal,
    DateTimeOffset OriginalTime,
    DateTimeOffset RecommendedTime,
    int ShiftMinutes,
    double PredictedTerminalOccupancy,
    string Reason);

public sealed record ScheduleOptimizationResult(
    DateTimeOffset GeneratedAt,
    IReadOnlyList<ScheduleRecommendation> Recommendations,
    int FlightsRescheduled,
    int RunwayConflictsResolved,
    string Advisory);

public sealed record FuelRecommendation(
    string FlightNumber,
    string AircraftType,
    double DistanceKm,
    double BaselineFuelKg,
    double RecommendedFuelKg,
    double EstimatedSavingsKg,
    double EstimatedCo2ReductionKg,
    string Recommendation);

public sealed record MaintenancePrediction(
    string AircraftId,
    string AircraftType,
    double FailureRiskPercent,
    string RiskBand,
    int HoursSinceService,
    int LandingCycles,
    string RecommendedAction);

public sealed record ModelHealth(
    string Name,
    string Task,
    string ValidationMetric,
    double MetricValue,
    int TrainingExamples,
    int ValidationExamples,
    string DataSource);

public sealed record AirportDashboard(
    DateTimeOffset GeneratedAt,
    string AirportCode,
    IReadOnlyList<MetricCard> Metrics,
    IReadOnlyList<FlightView> Flights,
    IReadOnlyList<CrowdForecastPoint> CrowdForecast,
    IReadOnlyList<FuelRecommendation> FuelRecommendations,
    IReadOnlyList<MaintenancePrediction> MaintenancePredictions,
    IReadOnlyList<ModelHealth> ModelHealth);
