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
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { forkJoin } from 'rxjs';
import { Chart, registerables } from 'chart.js';
import { RatesApiService } from './services/rates-api.service';
import {
  BaseCurrencyOverviewDto,
  CurrencyOption,
  RangePreset,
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
  private readonly sanitizer = inject(DomSanitizer);

  @ViewChild('historyCanvas') historyCanvas?: ElementRef<HTMLCanvasElement>;
  private chart?: Chart;
  private viewReady = false;

  private readonly presets: RangePreset[] = ['6M', '1A', '3A', 'MAX'];
  private preloadedSeries: Partial<Record<RangePreset, RateHistorySeriesDto>> = {};

  readonly currencies: CurrencyOption[] = [
    {
      code: 'USD',
      name: 'Dólar estadounidense',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="16" fill="#b22234"/><path d="M0 2.3h24M0 5.5h24M0 8.7h24M0 11.9h24M0 15.1h24" stroke="#fff" stroke-width="1.3"/><rect width="10" height="8.6" fill="#3c3b6e"/></svg>`
    },
    {
      code: 'CLP',
      name: 'Peso chileno',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="8" fill="#fff"/><rect y="8" width="24" height="8" fill="#d52b1e"/><rect width="8" height="8" fill="#0039a6"/></svg>`
    },
    {
      code: 'EUR',
      name: 'Euro',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="16" fill="#003399"/><circle cx="12" cy="8" r="4.5" fill="none" stroke="#ffcc00" stroke-width="1.2" stroke-dasharray="1.2 1.2"/></svg>`
    },
    {
      code: 'GBP',
      name: 'Libra esterlina',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="16" fill="#012169"/><path d="M0 0L24 16M24 0L0 16" stroke="#fff" stroke-width="3"/><path d="M0 0L24 16M24 0L0 16" stroke="#c8102e" stroke-width="1.5"/><path d="M12 0v16M0 8h24" stroke="#fff" stroke-width="5"/><path d="M12 0v16M0 8h24" stroke="#c8102e" stroke-width="3"/></svg>`
    },
    {
      code: 'JPY',
      name: 'Yen japonés',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="16" fill="#fff"/><circle cx="12" cy="8" r="4.5" fill="#bc002d"/></svg>`
    },
    {
      code: 'CAD',
      name: 'Dólar canadiense',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="6" height="16" fill="#d80621"/><rect x="6" width="12" height="16" fill="#fff"/><rect x="18" width="6" height="16" fill="#d80621"/><circle cx="12" cy="8" r="3" fill="#d80621"/></svg>`
    },
    {
      code: 'AUD',
      name: 'Dólar australiano',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="16" fill="#00008b"/><rect width="11" height="8" fill="#012169"/><path d="M0 0L11 8M11 0L0 8" stroke="#fff" stroke-width="1.6"/><circle cx="18" cy="5" r="1.4" fill="#fff"/><circle cx="17" cy="12" r="1.4" fill="#fff"/></svg>`
    },
    {
      code: 'CHF',
      name: 'Franco suizo',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="16" fill="#d52b1e"/><rect x="10.5" y="3.5" width="3" height="9" fill="#fff"/><rect x="7.5" y="6.5" width="9" height="3" fill="#fff"/></svg>`
    },
    {
      code: 'MXN',
      name: 'Peso mexicano',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="8" height="16" fill="#006847"/><rect x="8" width="8" height="16" fill="#fff"/><rect x="16" width="8" height="16" fill="#ce1126"/><circle cx="12" cy="8" r="2.2" fill="#8b4513"/></svg>`
    },
    {
      code: 'BRL',
      name: 'Real brasileño',
      flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="16" fill="#009b3a"/><polygon points="12,2 21,8 12,14 3,8" fill="#ffdf00"/><circle cx="12" cy="8" r="3.4" fill="#002776"/></svg>`
    }
  ];

  baseCurrency = 'USD';
  targetCurrency = 'CLP';
  amount = 1000;
  conversionDate = this.todayIso();
  rangePreset: RangePreset = '3A';
  currencyFilter = '';

  darkMode = localStorage.getItem('frank_dark_mode') === 'true';
  helpOpen = false;

  loadingHistory = false;
  loadingOverview = false;
  syncing = false;
  errorMessage = '';
  statusMessage = '';

  conversionResult?: RateConversionDto;
  historySeries?: RateHistorySeriesDto;
  overviewResult?: BaseCurrencyOverviewDto;

  ngOnInit(): void {
    this.refreshAll(false);
  }

  ngAfterViewInit(): void {
    this.viewReady = true;
    this.renderChart();
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
  }

  toggleDarkMode(): void {
    this.darkMode = !this.darkMode;
    localStorage.setItem('frank_dark_mode', String(this.darkMode));
    this.renderChart();
  }

  toggleHelp(): void {
    this.helpOpen = !this.helpOpen;
  }

  getCurrencyOption(code: string): CurrencyOption {
    const norm = code.toUpperCase();
    return (
      this.currencies.find((c) => c.code === norm) ?? {
        code: norm,
        name: norm,
        flagSvg: `<svg viewBox="0 0 24 16"><rect width="24" height="16" fill="#64748b"/></svg>`
      }
    );
  }

  getFlagSafeHtml(code: string): SafeHtml {
    return this.sanitizer.bypassSecurityTrustHtml(this.getCurrencyOption(code).flagSvg);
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

    this.refreshAll(false);
  }

  onCurrencyChange(): void {
    this.refreshAll(false);
  }

  applyRange(preset: RangePreset): void {
    this.rangePreset = preset;
    const cached = this.preloadedSeries[preset];
    if (cached) {
      this.historySeries = cached;
      this.loadingHistory = false;
      requestAnimationFrame(() => this.renderChart());
      return;
    }
    this.preloadAllRanges();
  }

  selectVariationTarget(targetCode: string): void {
    this.targetCurrency = targetCode;
    this.loadConversion();
    this.preloadAllRanges();
  }

  refreshAll(forceOverview = true): void {
    this.errorMessage = '';
    this.loadConversion();
    this.preloadAllRanges();
    this.loadOverview(forceOverview);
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
        this.refreshAll(true);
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

  private rangeDates(preset: RangePreset): { start: string; end: string } {
    const endDate = new Date(this.todayIso() + 'T00:00:00');
    const startDate = new Date(endDate);

    if (preset === '6M') startDate.setMonth(endDate.getMonth() - 6);
    else if (preset === '1A') startDate.setFullYear(endDate.getFullYear() - 1);
    else if (preset === '3A') startDate.setFullYear(endDate.getFullYear() - 3);
    else startDate.setFullYear(endDate.getFullYear() - 10);

    return {
      start: startDate.toISOString().slice(0, 10),
      end: endDate.toISOString().slice(0, 10)
    };
  }

  private preloadAllRanges(): void {
    this.loadingHistory = true;
    this.preloadedSeries = {};

    const requests = this.presets.map((preset) => {
      const { start, end } = this.rangeDates(preset);
      return this.api.getHistory(this.baseCurrency, this.targetCurrency, start, end, false);
    });

    forkJoin(requests).subscribe({
      next: (results) => {
        this.presets.forEach((preset, idx) => {
          this.preloadedSeries[preset] = results[idx];
        });
        this.historySeries = this.preloadedSeries[this.rangePreset];
        this.loadingHistory = false;
        requestAnimationFrame(() => this.renderChart());
      },
      error: (err) => {
        this.loadingHistory = false;
        this.errorMessage = err?.error?.message ?? 'No se pudo cargar el histórico.';
      }
    });
  }

  loadOverview(force = false): void {
    this.loadingOverview = true;
    this.api.getOverview(this.baseCurrency, undefined, force).subscribe({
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
    const textColor = this.darkMode ? '#cbd5e1' : '#334155';
    const gridColor = this.darkMode ? 'rgba(148, 163, 184, 0.16)' : 'rgba(15, 23, 42, 0.08)';

    this.chart = new Chart(canvas, {
      type: 'line',
      data: {
        labels,
        datasets: [
          {
            label: `${this.baseCurrency} → ${this.targetCurrency}`,
            data: values,
            borderColor: '#198754',
            backgroundColor: 'rgba(25, 135, 84, 0.16)',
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
        animation: false,
        interaction: { mode: 'index', intersect: false },
        plugins: { legend: { labels: { color: textColor } } },
        scales: {
          x: { ticks: { maxTicksLimit: 8, color: textColor }, grid: { color: gridColor } },
          y: { ticks: { color: textColor }, grid: { color: gridColor } }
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