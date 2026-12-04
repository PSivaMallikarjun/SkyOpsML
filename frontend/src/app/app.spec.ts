import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AirportApiService } from './airport-api.service';
import { App } from './app';
import { AirportDashboard } from './models';

const dashboard: AirportDashboard = {
  generatedAt: '2026-12-04T08:00:00Z',
  airportCode: 'SFO',
  metrics: [],
  flights: [],
  crowdForecast: [],
  fuelRecommendations: [],
  maintenancePredictions: [],
  modelHealth: [],
};

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        {
          provide: AirportApiService,
          useValue: {
            getDashboard: () => of(dashboard),
            optimizeSchedule: () => of({
              generatedAt: '2026-12-04T08:00:00Z',
              recommendations: [],
              flightsRescheduled: 0,
              runwayConflictsResolved: 0,
              advisory: 'Preview only',
            }),
          },
        },
      ],
    }).compileComponents();
  });

  it('loads the airport workspace and renders its operational overview', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('h1')?.textContent).toContain('Airport operations, in focus.');
    expect(compiled.textContent).toContain('SIMULATION DATA');
  });
});
