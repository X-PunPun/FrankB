using System.ComponentModel.DataAnnotations;

namespace AspFrankB.Entity
{
    /// <summary>
    /// Catálogo de divisas (ej. USD, EUR, CLP).
    /// En la arquitectura, representa una entidad de dominio que actúa como referencia maestra:
    /// - Symbol es el identificador lógico (código ISO) que usan las relaciones de tasas.
    /// - RatesFrom / RatesTo permiten navegar qué tasas salen o llegan a esta moneda.
    /// - IsActive ayuda a controlar divisas vigentes vs. históricas/retiradas sin borrar datos.
    /// </summary>

    public class Currency
    {
        public int Id { get; set; }

        [MaxLength(10)]
        public required string Symbol { get; set; } // Ej: USD, EUR, CLP

        [MaxLength(120)]
        public required string Name { get; set; }

        [MaxLength(10)]
        public string? IsoNumeric { get; set; }

        public int SubunitToUnit { get; set; } = 100;

        public bool IsActive { get; set; } = true;

        public ICollection<ExchangeRate>? RatesFrom { get; set; }
        public ICollection<ExchangeRate>? RatesTo { get; set; }
    }
}
