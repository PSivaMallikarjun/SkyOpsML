import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AirportDashboard, ScheduleOptimizationResult } from './models';

@Injectable({ providedIn: 'root' })
export class AirportApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api';

  getDashboard(): Observable<AirportDashboard> {
    return this.http.get<AirportDashboard>(`${this.baseUrl}/dashboard`);
  }

  optimizeSchedule(): Observable<ScheduleOptimizationResult> {
    return this.http.post<ScheduleOptimizationResult>(
      `${this.baseUrl}/operations/schedule/optimize`,
      {},
    );
  }
}
