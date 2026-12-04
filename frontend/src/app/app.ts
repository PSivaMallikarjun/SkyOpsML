import { CommonModule } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { AirportApiService } from './airport-api.service';
import {
  AirportDashboard,
  CrowdForecastPoint,
  ModelHealth,
  ScheduleOptimizationResult,
} from './models';

export type WorkspaceSection = 'overview' | 'schedule' | 'crowd' | 'fuel' | 'maintenance';

@Component({
  selector: 'app-root',
  imports: [CommonModule],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App implements OnInit {
  private readonly api = inject(AirportApiService);

  readonly dashboard = signal<AirportDashboard | null>(null);
  readonly activeSection = signal<WorkspaceSection>('overview');
  readonly loading = signal(true);
  readonly error = signal('');
  readonly optimizing = signal(false);
  readonly scheduleResult = signal<ScheduleOptimizationResult | null>(null);

  readonly navigation: Array<{ id: WorkspaceSection; label: string; icon: string }> = [
    { id: 'overview', label: 'Overview', icon: 'OV' },
    { id: 'schedule', label: 'Flight schedule', icon: 'FL' },
    { id: 'crowd', label: 'Terminal crowd', icon: 'CR' },
    { id: 'fuel', label: 'Fuel efficiency', icon: 'FU' },
    { id: 'maintenance', label: 'Maintenance', icon: 'MX' },
  ];

  readonly terminalForecast = computed(() => {
    const points = this.dashboard()?.crowdForecast ?? [];
    return ['T1', 'T2', 'T3'].map((terminal) => {
      const forecast = points.filter((point) => point.terminal === terminal);
      return {
        terminal,
        points: forecast,
        peak: forecast.reduce<CrowdForecastPoint | null>(
          (highest, point) => (!highest || point.occupancyPercent > highest.occupancyPercent ? point : highest),
          null,
        ),
      };
    });
  });

  readonly primaryTerminalForecast = computed(
    () => this.terminalForecast().find((terminal) => terminal.terminal === 'T1')?.points ?? [],
  );
  readonly activeLabel = computed(
    () => this.navigation.find((item) => item.id === this.activeSection())?.label ?? 'Overview',
  );
  readonly totalFuelSavings = computed(
    () => this.dashboard()?.fuelRecommendations.reduce((total, item) => total + item.estimatedSavingsKg, 0) ?? 0,
  );
  readonly totalCo2Reduction = computed(
    () => this.dashboard()?.fuelRecommendations.reduce((total, item) => total + item.estimatedCo2ReductionKg, 0) ?? 0,
  );

  ngOnInit(): void {
    this.loadDashboard();
  }

  loadDashboard(): void {
    this.loading.set(true);
    this.error.set('');
    this.api.getDashboard().subscribe({
      next: (dashboard) => {
        this.dashboard.set(dashboard);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Airport data could not be loaded. Check the API connection and try again.');
        this.loading.set(false);
      },
    });
  }

  selectSection(section: WorkspaceSection): void {
    this.activeSection.set(section);
  }

  optimizeSchedule(): void {
    if (this.optimizing()) {
      return;
    }

    this.optimizing.set(true);
    this.error.set('');
    this.api.optimizeSchedule().subscribe({
      next: (result) => {
        this.scheduleResult.set(result);
        this.optimizing.set(false);
      },
      error: () => {
        this.error.set('Schedule optimization failed. The published flight plan has not been changed.');
        this.optimizing.set(false);
      },
    });
  }

  barHeight(value: number): number {
    return Math.max(value, 4);
  }

  statusClass(status: string): string {
    return `status-${status.toLowerCase().replaceAll(' ', '-')}`;
  }

  modelMetric(name: string): ModelHealth | undefined {
    return this.dashboard()?.modelHealth.find((model) => model.name === name);
  }
}
