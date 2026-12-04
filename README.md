# SkyOpsML

Airport operations intelligence simulator built with Angular, ASP.NET Core, and ML.NET. The dashboard combines flight scheduling, terminal crowd forecasts, fuel-efficiency estimates, and aircraft maintenance risk signals.

## Workspaces

- **Flight schedule:** previews alternate flight slots using predicted terminal occupancy, existing delay signals, and runway spacing.
- **Terminal crowd:** predicts occupancy for three terminals over the next eight hours.
- **Fuel efficiency:** compares baseline and economy-cruise fuel estimates for scheduled departures.
- **Maintenance:** ranks synthetic aircraft telemetry by predicted near-term maintenance risk.
- **Model health:** reports held-out validation metrics for the crowd, fuel, and maintenance models.

All recommendations are advisory. The schedule optimizer returns a preview and never changes a published slot.

## Data and model limitations

This repository is a simulator, not a live airport integration. Flight, passenger, fuel, and aircraft telemetry are generated synthetic scenarios. The ML.NET models are trained at API startup from those generated examples and their validation metrics are reported in the application. They are not trained or validated on operational airline data and must not be used for real dispatch, fuel release, passenger control, or airworthiness decisions.

## Run locally

Requirements: .NET 10 SDK and Node.js 24 with npm.

1. Start the API from the repository root:

   ```powershell
   dotnet run --project backend\SkyOps.Api\SkyOps.Api.csproj --urls http://localhost:5180
   ```

2. In a second terminal, install and start the Angular app:

   ```powershell
   Set-Location frontend
   npm ci
   npm start
   ```

The Angular development server proxies `/api` requests to `http://localhost:5180`. The API health check is available at `/api/health`; OpenAPI is available at `/openapi/v1.json` in Development.

Open `SkyOpsML.sln` in Visual Studio to work on the ASP.NET Core API. Run the Angular workspace separately using the commands above.

## API

- `GET /api/health`
- `GET /api/dashboard`
- `GET /api/flights`
- `POST /api/operations/schedule/optimize`
- `GET /api/operations/crowd-forecast`
- `GET /api/operations/fuel-recommendations`
- `GET /api/operations/maintenance-predictions`
- `GET /api/models/health`

## Deploy to Vercel

The repository includes Vercel Services routing and a container for each application. `/api/*` routes to the .NET API; other paths route to the Angular static site. The API container publishes on port 80, and the frontend Nginx server falls back to `index.html` for Angular routes.

Vercel's Container Runtime is currently in Beta and supports Dockerfiles on all plans. Connect this repository to a Vercel project and deploy from the repository root. If Vercel does not select the Container preset automatically, set the project's framework preset to **Container**. The build uses the two service Dockerfiles referenced in `vercel.json`.

The app requires no API keys or external database. A Vercel deployment remains a synthetic-data demo unless you separately design and validate secure integrations and production-grade data/model governance.
