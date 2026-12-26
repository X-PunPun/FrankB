namespace AspFrankB.DTOs
{
    public sealed class RateHistoryPointDto
    {
        public DateTime Date { get; set; }
        public decimal Rate { get; set; }
        public string? ProviderKey { get; set; }
    }

    public sealed class RateHistorySeriesDto
    {
        public string BaseCurrency { get; set; } = string.Empty;
        public string TargetCurrency { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int Count { get; set; }
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
        public decimal? Average { get; set; }
        public decimal? ChangePercentage { get; set; }
        public List<RateHistoryPointDto> Points { get; set; } = [];
    }

    public sealed class CurrencyVariationItemDto
    {
        public string TargetCurrency { get; set; } = string.Empty;
        public decimal LatestRate { get; set; }
        public DateTime LatestDate { get; set; }
        public decimal? PreviousRate { get; set; }
        public DateTime? PreviousDate { get; set; }
        public decimal? AbsoluteChange { get; set; }
        public decimal? PercentageChange { get; set; }
    }

    public sealed class BaseCurrencyOverviewDto
    {
        public string BaseCurrency { get; set; } = string.Empty;
        public DateTime ReferenceDate { get; set; }
        public List<CurrencyVariationItemDto> Variations { get; set; } = [];
    }
}