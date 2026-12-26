import {
  AfterViewInit,
  Component,
  ElementRef,
  OnDestroy,
  OnInit,
  ViewChild,
  inject
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Chart, registerables } from 'chart.js';
import { RatesApiService } from './services/rates-api.service';
import {
  BaseCurrencyOverviewDto,
  CurrencyOption,
  RateConversionDto,
  RateHistorySeriesDto
} from './models/rates.models';

Chart.register(...registerables);

@Component({
  selector: 'app-root',
  imports: [CommonModule, FormsModule],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App implements OnInit, AfterViewInit, OnDestroy {
  private readonly api = inject(RatesApiService);

  @ViewChild('historyCanvas') historyCanvas?: ElementRef<HTMLCanvasElement>;
  private chart?: Chart;
  private viewReady = false;

  readonly currencies: CurrencyOption[] = [
    { code: 'USD', name: 'Dólar estadounidense', countryCode: 'us', flag: '🇺🇸' },
    { code: 'CLP', name: 'Peso chileno', countryCode: 'cl', flag: '🇨🇱' },
    { code: 'EUR', name: 'Euro', countryCode: 'eu', flag: '🇪🇺' },
    { code: 'GBP', name: 'Libra esterlina', countryCode: 'gb', flag: '🇬🇧' },
    { code: 'JPY', name: 'Yen japonés', countryCode: 'jp', flag: '🇯🇵' },
    { code: 'CAD', name: 'Dólar canadiense', countryCode: 'ca', flag: '🇨🇦' },
    { code: 'AUD', name: 'Dólar australiano', countryCode: 'au', flag: '🇦🇺' },
    { code: 'CHF', name: 'Franco suizo', countryCode: 'ch', flag: '🇨🇭' },
    { code: 'MXN', name: 'Peso mexicano', countryCode: 'mx', flag: '🇲🇽' },
    { code: 'BRL', name: 'Real brasileño', countryCode: 'br', flag: '🇧🇷' }
  ];

  // Estado principal (siempre arranca en fecha actual local)
  baseCurrency = 'USD';
  targetCurrency = 'CLP';
  amount = 1000;
  conversionDate = this.todayIso();
  rangePreset: '6M' | '1A' | '3A' | 'MAX' = '3A';
  currencyFilter = '';

  // Datos y estados
  loadingHistory = false;
  loadingOverview = false;
  syncing = false;
  errorMessage = '';
  statusMessage = '';

  conversionResult?: RateConversionDto;
  historySeries?: RateHistorySeriesDto;
  overviewResult?: BaseCurrencyOverviewDto;

  ngOnInit(): void {
    this.refreshAll();
  }

  ngAfterViewInit(): void {
    this.viewReady = true;
    this.renderChart();
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
  }

  getCurrencyOption(code: string): CurrencyOption {
    const norm = code.toUpperCase();
    return (
      this.currencies.find((c) => c.code === norm) ?? {
        code: norm,
        name: norm,
        countryCode: 'un',
        flag: '🏳️'
      }
    );
  }

  getFlagEmoji(code: string): string {
    return this.getCurrencyOption(code).flag;
  }

  getFlagUrl(code: string): string {
    const country = this.getCurrencyOption(code).countryCode;
    return `https://flagcdn.com/w24/${country}.png`;
  }

  get filteredVariations() {
    const list = this.overviewResult?.variations ?? [];
    const term = this.currencyFilter.trim().toUpperCase();
    if (!term) return list;
    return list.filter((item) => item.targetCurrency.toUpperCase().includes(term));
  }

  swapCurrencies(): void {
    const prevBase = this.baseCurrency;
    this.baseCurrency = this.targetCurrency;
    this.targetCurrency = prevBase;

    if (this.conversionResult?.convertedAmount) {
      this.amount = Number(this.conversionResult.convertedAmount.toFixed(2));
    }

    this.refreshAll();
  }

  onCurrencyChange(): void {
    this.refreshAll();
  }

  applyRange(preset: '6M' | '1A' | '3A' | 'MAX'): void {
    this.rangePreset = preset;
    this.loadHistory();
  }

  selectVariationTarget(targetCode: string): void {
    this.targetCurrency = targetCode;
    this.refreshAll();
  }

  refreshAll(): void {
    this.errorMessage = '';
    this.loadConversion();
    this.loadHistory();
    this.loadOverview();
  }

  syncCurrentCurrencies(): void {
    this.syncing = true;
    this.statusMessage = '';
    this.errorMessage = '';

    const end = this.todayIso();
    const startDate = new Date();
    startDate.setFullYear(startDate.getFullYear() - 3);
    const start = startDate.toISOString().slice(0, 10);

    const quotes = this.currencies
      .map((c) => c.code)
      .filter((c) => c !== this.baseCurrency.toUpperCase())
      .join(',');

    this.api.syncHistory(this.baseCurrency, start, end, quotes).subscribe({
      next: (res) => {
        this.syncing = false;
        this.statusMessage = `${res.message} (${res.inserted} registros nuevos)`;
        this.refreshAll();
      },
      error: (err) => {
        this.syncing = false;
        this.errorMessage = err?.error?.message ?? 'No se pudo sincronizar el catálogo.';
      }
    });
  }

  loadConversion(): void {
    const validAmount = this.amount > 0 ? this.amount : 1;
    const dateParam = this.conversionDate || this.todayIso();

    this.api
      .convert(this.baseCurrency, this.targetCurrency, validAmount, dateParam)
      .subscribe({
        next: (res) => {
          this.conversionResult = res;
        },
        error: (err) => {
          this.conversionResult = undefined;
          this.errorMessage = err?.error?.message ?? 'No se pudo calcular la conversión.';
        }
      });
  }

  loadHistory(): void {
    this.loadingHistory = true;

    const endDate = new Date(this.todayIso() + 'T00:00:00');
    const startDate = new Date(endDate);

    if (this.rangePreset === '6M') startDate.setMonth(endDate.getMonth() - 6);
    else if (this.rangePreset === '1A') startDate.setFullYear(endDate.getFullYear() - 1);
    else if (this.rangePreset === '3A') startDate.setFullYear(endDate.getFullYear() - 3);
    else startDate.setFullYear(endDate.getFullYear() - 10);

    const start = startDate.toISOString().slice(0, 10);
    const end = endDate.toISOString().slice(0, 10);

    this.api.getHistory(this.baseCurrency, this.targetCurrency, start, end, true).subscribe({
      next: (res) => {
        this.historySeries = res;
        this.loadingHistory = false;
        setTimeout(() => this.renderChart(), 0);
      },
      error: (err) => {
        this.loadingHistory = false;
        this.errorMessage = err?.error?.message ?? 'No se pudo cargar el histórico.';
      }
    });
  }

  loadOverview(): void {
    this.loadingOverview = true;
    this.api.getOverview(this.baseCurrency).subscribe({
      next: (res) => {
        this.overviewResult = res;
        this.loadingOverview = false;
      },
      error: (err) => {
        this.loadingOverview = false;
        this.errorMessage = err?.error?.message ?? 'No se pudo cargar el listado de monedas.';
      }
    });
  }

  private renderChart(): void {
    if (!this.viewReady) return;
    const canvas = this.historyCanvas?.nativeElement;
    const points = this.historySeries?.points ?? [];
    if (!canvas || points.length === 0) {
      this.chart?.destroy();
      this.chart = undefined;
      return;
    }

    this.chart?.destroy();

    const labels = points.map((p) => p.date.slice(0, 10));
    const values = points.map((p) => p.rate);

    this.chart = new Chart(canvas, {
      type: 'line',
      data: {
        labels,
        datasets: [
          {
            label: `${this.baseCurrency} → ${this.targetCurrency}`,
            data: values,
            borderColor: '#198754',
            backgroundColor: 'rgba(25, 135, 84, 0.12)',
            fill: true,
            borderWidth: 2,
            pointRadius: 0,
            tension: 0.15
          }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        interaction: { mode: 'index', intersect: false },
        plugins: { legend: { display: true } },
        scales: {
          x: { ticks: { maxTicksLimit: 8 } }
        }
      }
    });
  }

  private todayIso(): string {
    const now = new Date();
    const tzOffset = now.getTimezoneOffset() * 60000;
    return new Date(now.getTime() - tzOffset).toISOString().slice(0, 10);
  }
}