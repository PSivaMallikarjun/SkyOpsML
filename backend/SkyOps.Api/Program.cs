using SkyOps.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton<MachineLearningService>();
builder.Services.AddSingleton<AirportOperationsService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "skyops-airport-operations",
    dataMode = "synthetic-demo"
}));
app.MapGet("/api/dashboard", (AirportOperationsService operations) =>
    Results.Ok(operations.GetDashboard()));
app.MapGet("/api/flights", (AirportOperationsService operations) =>
    Results.Ok(operations.GetFlights()));
app.MapPost("/api/operations/schedule/optimize", (AirportOperationsService operations) =>
    Results.Ok(operations.OptimizeSchedule()));
app.MapGet("/api/operations/crowd-forecast", (AirportOperationsService operations) =>
    Results.Ok(operations.GetCrowdForecast()));
app.MapGet("/api/operations/fuel-recommendations", (AirportOperationsService operations) =>
    Results.Ok(operations.GetFuelRecommendations()));
app.MapGet("/api/operations/maintenance-predictions", (AirportOperationsService operations) =>
    Results.Ok(operations.GetMaintenancePredictions()));
app.MapGet("/api/models/health", (MachineLearningService models) =>
    Results.Ok(models.GetModelHealth()));

app.Run();
