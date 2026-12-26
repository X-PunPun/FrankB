namespace AspFrankB.DTOs
{
    /// <summary>
    /// DTO de salida para devolver una tasa almacenada al cliente (API/Postman).
    /// </summary>
    
    public class ExchangeRateDto
    {
        public int Id { get; set; }
        public string BaseCurrency { get; set; } = string.Empty;
        public string TargetCurrency { get; set; } = string.Empty;
        public decimal Rate { get; set; }
        public DateTime Date { get; set; }
        public string? ProviderKey { get; set; }
    }
}