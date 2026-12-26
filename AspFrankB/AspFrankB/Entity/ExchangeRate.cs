using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AspFrankB.Entity
{
    /// <summary>
    /// Entidad principal del negocio: guarda el valor de conversión entre BaseCurrency y TargetCurrency
    /// en una fecha concreta (Date).
    /// - Rate usa decimal(18,6) para evitar errores de redondeo financieros.
    /// - ProviderKey es opcional: null indica un dato combinado o cargado manualmente;
    ///   un valor (ej. "ECB") indica el origen específico.
    /// </summary>

    public class ExchangeRate
    {
        public int Id { get; set; }

        [MaxLength(10)]
        public required string BaseCurrency { get; set; }

        [MaxLength(10)]
        public required string TargetCurrency { get; set; }

        [Column(TypeName = "decimal(18, 6)")]
        public decimal Rate { get; set; }

        public DateTime Date { get; set; }

        [MaxLength(30)]
        public string? ProviderKey { get; set; } // Null = combinado/manual, o ej. "ECB"

        public Currency? BaseCurrencyObj { get; set; }
        public Currency? TargetCurrencyObj { get; set; }
        public Provider? ProviderObj { get; set; }
    }
}
