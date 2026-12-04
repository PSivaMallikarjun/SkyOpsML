export interface MetricCard {
  label: string;
  value: number;
  unit: string;
  detail: string;
  tone: string;
}

export interface FlightView {
  flightNumber: string;
  airline: string;
  route: string;
  direction: string;
  scheduledDeparture: string;
  estimatedDelayMinutes: number;
  passengers: number;
  terminal: string;
  gate: string;
  aircraftId: string;
  aircraftType: string;
  status: string;
}

export interface CrowdForecastPoint {
  time: string;
  terminal: string;
  predictedPassengers: number;
  occupancyPercent: number;
  riskBand: string;
}

export interface FuelRecommendation {
  flightNumber: string;
  aircraftType: string;
  distanceKm: number;
  baselineFuelKg: number;
  recommendedFuelKg: number;
  estimatedSavingsKg: number;
  estimatedCo2ReductionKg: number;
  recommendation: string;
}

export interface MaintenancePrediction {
  aircraftId: string;
  aircraftType: string;
  failureRiskPercent: number;
  riskBand: string;
  hoursSinceService: number;
  landingCycles: number;
  recommendedAction: string;
}

export interface ModelHealth {
  name: string;
  task: string;
  validationMetric: string;
  metricValue: number;
  trainingExamples: number;
  validationExamples: number;
  dataSource: string;
}

export interface AirportDashboard {
  generatedAt: string;
  airportCode: string;
  metrics: MetricCard[];
  flights: FlightView[];
  crowdForecast: CrowdForecastPoint[];
  fuelRecommendations: FuelRecommendation[];
  maintenancePredictions: MaintenancePrediction[];
  modelHealth: ModelHealth[];
}

export interface ScheduleRecommendation {
  flightNumber: string;
  terminal: string;
  originalTime: string;
  recommendedTime: string;
  shiftMinutes: number;
  predictedTerminalOccupancy: number;
  reason: string;
}

export interface ScheduleOptimizationResult {
  generatedAt: string;
  recommendations: ScheduleRecommendation[];
  flightsRescheduled: number;
  runwayConflictsResolved: number;
  advisory: string;
}
