import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  BaseCurrencyOverviewDto,
  RateConversionDto,
  RateHistorySeriesDto
} from '../models/rates.models';

@Injectable({ providedIn: 'root' })
export class RatesApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = 'https://localhost:7142/api/rates';

  convert(
    baseCur: string,
    targetCur: string,
    amount: number,
    date?: string
  ): Observable<RateConversionDto> {
    let params = new HttpParams()
      .set('baseCur', baseCur)
      .set('targetCur', targetCur)
      .set('amount', amount.toString());

    if (date) {
      params = params.set('date', date);
    }

    return this.http.get<RateConversionDto>(`${this.baseUrl}/convert`, { params });
  }

  getHistory(
    baseCur: string,
    targetCur: string,
    start: string,
    end: string,
    autoSyncIfEmpty = true
  ): Observable<RateHistorySeriesDto> {
    const params = new HttpParams()
      .set('baseCur', baseCur)
      .set('targetCur', targetCur)
      .set('start', start)
      .set('end', end)
      .set('autoSyncIfEmpty', String(autoSyncIfEmpty));

    return this.http.get<RateHistorySeriesDto>(`${this.baseUrl}/history`, { params });
  }

  getOverview(baseCur: string, quotes?: string): Observable<BaseCurrencyOverviewDto> {
    let params = new HttpParams().set('baseCur', baseCur);
    if (quotes?.trim()) {
      params = params.set('quotes', quotes.trim());
    }
    return this.http.get<BaseCurrencyOverviewDto>(`${this.baseUrl}/overview`, { params });
  }

  syncHistory(
    baseCurrency: string,
    start: string,
    end: string,
    quotes?: string
  ): Observable<{ message: string; inserted: number }> {
    let params = new HttpParams()
      .set('baseCurrency', baseCurrency)
      .set('start', start)
      .set('end', end);

    if (quotes?.trim()) {
      params = params.set('quotes', quotes.trim());
    }

    return this.http.post<{ message: string; inserted: number }>(
      `${this.baseUrl}/sync-history`,
      null,
      { params }
    );
  }
}