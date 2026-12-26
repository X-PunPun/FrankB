namespace AspFrankB.DTOs
{
    /// <summary>
    /// DTOs analíticos para reportes, comparaciones y futuros gráficos:
    /// - RateAverageDto: promedio en un rango de fechas.
    /// - RateMinMaxDto: mínimo, máximo y fechas en que ocurrieron.
    /// - RateComparisonDto: comparación porcentual entre dos fechas o períodos.
    /// - RateConversionDto: resultado de convertir un monto entre dos divisas.
    /// </summary>
    
    public class RateAverageDto
    {
        public string BaseCurrency { get; set; } = string.Empty;
        public string TargetCurrency { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int SampleCount { get; set; }
        public decimal Average { get; set; }
    }

    public class RateMinMaxDto
    {
        public string BaseCurrency { get; set; } = string.Empty;
        public string TargetCurrency { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal Min { get; set; }
        public DateTime? MinDate { get; set; }
        public decimal Max { get; set; }
        public DateTime? MaxDate { get; set; }
    }

    public class RateComparisonDto
    {
        public string BaseCurrency { get; set; } = string.Empty;
        public string TargetCurrency { get; set; } = string.Empty;
        public DateTime PreviousDate { get; set; }
        public decimal PreviousRate { get; set; }
        public DateTime CurrentDate { get; set; }
        public decimal CurrentRate { get; set; }
        public decimal AbsoluteChange { get; set; }
        public decimal PercentageChange { get; set; }
    }

    public class RateConversionDto
    {
        public string BaseCurrency { get; set; } = string.Empty;
        public string TargetCurrency { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public decimal Rate { get; set; }
        public decimal ConvertedAmount { get; set; }
        public DateTime Date { get; set; }
    }
}