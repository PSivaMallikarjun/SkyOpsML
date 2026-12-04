using Microsoft.ML;
using SkyOps.Api.Models;

namespace SkyOps.Api.Services;

public sealed class MachineLearningService
{
    private readonly MLContext _ml = new(seed: 42);
    private readonly ITransformer _crowdModel;
    private readonly ITransformer _fuelModel;
    private readonly ITransformer _maintenanceModel;
    private readonly List<ModelHealth> _modelHealth = [];

    public MachineLearningService()
    {
        var crowd = TrainCrowdModel();
        _crowdModel = crowd.Model;
        _modelHealth.Add(crowd.Health);

        var fuel = TrainFuelModel();
        _fuelModel = fuel.Model;
        _modelHealth.Add(fuel.Health);

        var maintenance = TrainMaintenanceModel();
        _maintenanceModel = maintenance.Model;
        _modelHealth.Add(maintenance.Health);
    }

    public IReadOnlyList<ModelHealth> GetModelHealth() => _modelHealth;

    public double PredictCrowd(
        string terminal,
        DateTimeOffset time,
        int scheduledPassengers,
        int delayedFlights)
    {
        var engine = _ml.Model.CreatePredictionEngine<CrowdTrainingSample, RegressionOutput>(_crowdModel);
        var prediction = engine.Predict(new CrowdTrainingSample
        {
            Terminal = terminal,
            Hour = time.Hour,
            DayOfWeek = (float)time.DayOfWeek,
            ScheduledPassengers = scheduledPassengers,
            DelayedFlights = delayedFlights
        });

        return Math.Clamp(prediction.Score, 0, 100);
    }

    public double PredictFuelKg(
        string aircraftType,
        double distanceKm,
        double payloadKg,
        float headwindKph,
        float cruiseSpeedKph)
    {
        var engine = _ml.Model.CreatePredictionEngine<FuelTrainingSample, RegressionOutput>(_fuelModel);
        var prediction = engine.Predict(new FuelTrainingSample
        {
            AircraftType = aircraftType,
            PayloadPerKm = distanceKm > 0 ? (float)(payloadKg / distanceKm) : 0,
            HeadwindKph = headwindKph,
            CruiseSpeedKph = cruiseSpeedKph
        });

        return Math.Max(0, prediction.Score * (float)distanceKm);
    }

    public double PredictMaintenanceRisk(
        string aircraftType,
        int hoursSinceService,
        int landingCycles,
        float vibrationIndex,
        float oilTemperatureC)
    {
        var engine = _ml.Model.CreatePredictionEngine<MaintenanceTrainingSample, BinaryOutput>(_maintenanceModel);
        var prediction = engine.Predict(new MaintenanceTrainingSample
        {
            AircraftType = aircraftType,
            HoursSinceService = hoursSinceService,
            LandingCycles = landingCycles,
            VibrationIndex = vibrationIndex,
            OilTemperatureC = oilTemperatureC
        });

        return Math.Clamp(prediction.Probability, 0, 1);
    }

    private (ITransformer Model, ModelHealth Health) TrainCrowdModel()
    {
        var samples = CreateCrowdSamples();
        var splitIndex = (int)(samples.Count * 0.8);
        var trainingData = _ml.Data.LoadFromEnumerable(samples.Take(splitIndex));
        var validationData = _ml.Data.LoadFromEnumerable(samples.Skip(splitIndex));

        var pipeline = _ml.Transforms.Categorical.OneHotEncoding(
                "TerminalEncoded",
                nameof(CrowdTrainingSample.Terminal))
            .Append(_ml.Transforms.Concatenate(
                "Features",
                nameof(CrowdTrainingSample.Hour),
                nameof(CrowdTrainingSample.DayOfWeek),
                nameof(CrowdTrainingSample.ScheduledPassengers),
                nameof(CrowdTrainingSample.DelayedFlights),
                "TerminalEncoded"))
            .Append(_ml.Transforms.NormalizeMeanVariance("Features"))
            .Append(_ml.Regression.Trainers.Sdca(
                labelColumnName: nameof(CrowdTrainingSample.Label),
                featureColumnName: "Features"));

        var model = pipeline.Fit(trainingData);
        var metrics = _ml.Regression.Evaluate(model.Transform(validationData), nameof(CrowdTrainingSample.Label));

        return (model, new ModelHealth(
            "Terminal occupancy",
            "Regression",
            "Validation RMSE (percentage points)",
            Math.Round(metrics.RootMeanSquaredError, 2),
            splitIndex,
            samples.Count - splitIndex,
            "Synthetic time-ordered scenarios"));
    }

    private (ITransformer Model, ModelHealth Health) TrainFuelModel()
    {
        var samples = CreateFuelSamples();
        var split = _ml.Data.TrainTestSplit(_ml.Data.LoadFromEnumerable(samples), testFraction: 0.2, seed: 42);
        var pipeline = _ml.Transforms.Categorical.OneHotEncoding(
                "AircraftEncoded",
                nameof(FuelTrainingSample.AircraftType))
            .Append(_ml.Transforms.Concatenate(
                "Features",
                nameof(FuelTrainingSample.PayloadPerKm),
                nameof(FuelTrainingSample.HeadwindKph),
                nameof(FuelTrainingSample.CruiseSpeedKph),
                "AircraftEncoded"))
            .Append(_ml.Transforms.NormalizeMeanVariance("Features"))
            .Append(_ml.Regression.Trainers.Sdca(
                labelColumnName: nameof(FuelTrainingSample.Label),
                featureColumnName: "Features"));

        var model = pipeline.Fit(split.TrainSet);
        var metrics = _ml.Regression.Evaluate(model.Transform(split.TestSet), nameof(FuelTrainingSample.Label));
        var trainingExamples = samples.Count - (int)(samples.Count * 0.2);

        return (model, new ModelHealth(
            "Fuel burn",
            "Regression",
            "Validation RMSE (kg/km)",
            Math.Round(metrics.RootMeanSquaredError, 3),
            trainingExamples,
            samples.Count - trainingExamples,
            "Synthetic aircraft performance scenarios"));
    }

    private (ITransformer Model, ModelHealth Health) TrainMaintenanceModel()
    {
        var samples = CreateMaintenanceSamples();
        var split = _ml.Data.TrainTestSplit(_ml.Data.LoadFromEnumerable(samples), testFraction: 0.2, seed: 42);
        var pipeline = _ml.Transforms.Categorical.OneHotEncoding(
                "AircraftEncoded",
                nameof(MaintenanceTrainingSample.AircraftType))
            .Append(_ml.Transforms.Concatenate(
                "Features",
                nameof(MaintenanceTrainingSample.HoursSinceService),
                nameof(MaintenanceTrainingSample.LandingCycles),
                nameof(MaintenanceTrainingSample.VibrationIndex),
                nameof(MaintenanceTrainingSample.OilTemperatureC),
                "AircraftEncoded"))
            .Append(_ml.Transforms.NormalizeMeanVariance("Features"))
            .Append(_ml.BinaryClassification.Trainers.SdcaLogisticRegression(
                labelColumnName: nameof(MaintenanceTrainingSample.Label),
                featureColumnName: "Features"));

        var model = pipeline.Fit(split.TrainSet);
        var metrics = _ml.BinaryClassification.Evaluate(
            model.Transform(split.TestSet),
            nameof(MaintenanceTrainingSample.Label));
        var trainingExamples = samples.Count - (int)(samples.Count * 0.2);

        return (model, new ModelHealth(
            "Maintenance risk",
            "Binary classification",
            "Validation AUC",
            Math.Round(metrics.AreaUnderRocCurve, 3),
            trainingExamples,
            samples.Count - trainingExamples,
            "Synthetic maintenance scenarios"));
    }

    private static List<CrowdTrainingSample> CreateCrowdSamples()
    {
        var samples = new List<CrowdTrainingSample>();
        var terminals = new[] { "T1", "T2", "T3" };

        for (var day = 0; day < 84; day++)
        {
            for (var hour = 5; hour <= 23; hour++)
            {
                foreach (var terminal in terminals)
                {
                    var terminalIndex = Array.IndexOf(terminals, terminal);
                    var peakFactor = hour is >= 6 and <= 9 or >= 16 and <= 19 ? 18 : 0;
                    var weekendFactor = day % 7 is 5 or 6 ? 7 : 0;
                    var scheduledPassengers = 280 + (hour * 29 + day * 17 + terminalIndex * 83) % 1050;
                    var delayedFlights = (hour + day + terminalIndex * 2) % 5;
                    var noise = ((day * 7 + hour * 3 + terminalIndex) % 9) - 4;
                    var terminalFactor = terminalIndex * 3.5f;
                    var occupancy = Math.Clamp(
                        16 + scheduledPassengers * 0.034 + delayedFlights * 4.2 +
                        peakFactor + weekendFactor + terminalFactor + noise,
                        5,
                        99);

                    samples.Add(new CrowdTrainingSample
                    {
                        Terminal = terminal,
                        Hour = hour,
                        DayOfWeek = day % 7,
                        ScheduledPassengers = scheduledPassengers,
                        DelayedFlights = delayedFlights,
                        Label = (float)occupancy
                    });
                }
            }
        }

        return samples;
    }

    private static List<FuelTrainingSample> CreateFuelSamples()
    {
        var samples = new List<FuelTrainingSample>();
        var aircraftTypes = new[] { "A320", "A321", "B737", "B787", "A350" };
        var fuelRates = new[] { 0.66f, 0.72f, 0.69f, 1.12f, 1.08f };
        var random = new Random(73);

        for (var index = 0; index < 1200; index++)
        {
            var aircraftIndex = index % aircraftTypes.Length;
            var distance = 250 + (float)random.NextDouble() * 9500;
            var payload = 4000 + (float)random.NextDouble() * 42000;
            var headwind = (float)random.NextDouble() * 65;
            var speed = 760 + (float)random.NextDouble() * 110;
            var fuelBurn = distance * fuelRates[aircraftIndex]
                + payload * 0.016f
                + headwind * distance * 0.00038f
                + Math.Max(0, speed - 790) * distance * 0.0009f;

            samples.Add(new FuelTrainingSample
            {
                AircraftType = aircraftTypes[aircraftIndex],
                PayloadPerKm = payload / distance,
                HeadwindKph = headwind,
                CruiseSpeedKph = speed,
                Label = fuelBurn / distance
            });
        }

        return samples;
    }

    private static List<MaintenanceTrainingSample> CreateMaintenanceSamples()
    {
        var samples = new List<MaintenanceTrainingSample>();
        var aircraftTypes = new[] { "A320", "A321", "B737", "B787", "A350" };
        var random = new Random(91);

        for (var index = 0; index < 1600; index++)
        {
            var hours = random.Next(100, 7501);
            var cycles = random.Next(30, 3201);
            var vibration = 0.2f + (float)random.NextDouble() * 2.2f;
            var temperature = 68 + (float)random.NextDouble() * 43;
            var riskScore = -4.1 + hours / 2100d + cycles / 1150d
                + (vibration - 0.7f) * 1.35
                + (temperature - 82) / 32d;
            var probability = 1d / (1d + Math.Exp(-riskScore));

            samples.Add(new MaintenanceTrainingSample
            {
                AircraftType = aircraftTypes[index % aircraftTypes.Length],
                HoursSinceService = hours,
                LandingCycles = cycles,
                VibrationIndex = vibration,
                OilTemperatureC = temperature,
                Label = random.NextDouble() < probability
            });
        }

        return samples;
    }

    private sealed class CrowdTrainingSample
    {
        public string Terminal { get; set; } = "";
        public float Hour { get; set; }
        public float DayOfWeek { get; set; }
        public float ScheduledPassengers { get; set; }
        public float DelayedFlights { get; set; }
        public float Label { get; set; }
    }

    private sealed class FuelTrainingSample
    {
        public string AircraftType { get; set; } = "";
        public float PayloadPerKm { get; set; }
        public float HeadwindKph { get; set; }
        public float CruiseSpeedKph { get; set; }
        public float Label { get; set; }
    }

    private sealed class MaintenanceTrainingSample
    {
        public string AircraftType { get; set; } = "";
        public float HoursSinceService { get; set; }
        public float LandingCycles { get; set; }
        public float VibrationIndex { get; set; }
        public float OilTemperatureC { get; set; }
        public bool Label { get; set; }
    }

    private sealed class RegressionOutput
    {
        public float Score { get; set; }
    }

    private sealed class BinaryOutput
    {
        public bool PredictedLabel { get; set; }
        public float Probability { get; set; }
        public float Score { get; set; }
    }
}
