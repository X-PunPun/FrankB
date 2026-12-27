export type RangePreset = '6M' | '1A' | '3A' | 'MAX';

export interface CurrencyOption {
  code: string;
  name: string;
  flagSvg: string; // SVG inline o data URI
}

export interface RateConversionDto {
  baseCurrency: string;
  targetCurrency: string;
  amount: number;
  rate: number;
  convertedAmount: number;
  date: string;
}

export interface RateHistoryPointDto {
  date: string;
  rate: number;
  providerKey?: string | null;
}

export interface RateHistorySeriesDto {
  baseCurrency: string;
  targetCurrency: string;
  startDate: string;
  endDate: string;
  count: number;
  min?: number | null;
  max?: number | null;
  average?: number | null;
  changePercentage?: number | null;
  points: RateHistoryPointDto[];
}

export interface CurrencyVariationItemDto {
  targetCurrency: string;
  latestRate: number;
  latestDate: string;
  previousRate?: number | null;
  previousDate?: string | null;
  absoluteChange?: number | null;
  percentageChange?: number | null;
}

export interface BaseCurrencyOverviewDto {
  baseCurrency: string;
  referenceDate: string;
  variations: CurrencyVariationItemDto[];
}