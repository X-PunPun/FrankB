namespace AspFrankB.DTOs
{
    /// <summary>
    /// DTO de entrada para crear o actualizar una tasa de cambio de forma manual.
    /// Evita exponer el Id ni las propiedades de navegación de Entity Framework.
    /// </summary>
     
    public class CreateExchangeRateDto
    {
        public required string BaseCurrency { get; set; }   // Ej: USD
        public required string TargetCurrency { get; set; } // Ej: CLP
        public decimal Rate { get; set; }
        public DateTime Date { get; set; }
        public string? ProviderKey { get; set; }            // Opcional, ej: ECB
    }
}