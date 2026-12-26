using System.ComponentModel.DataAnnotations;

namespace AspFrankB.Entity
{
    /// <summary>
    /// Representa una fuente oficial de tipos de cambio de Frankfurter v2 (ej. ECB, NBP).
    /// Sirve para guardar trazabilidad: saber de qué banco central o proveedor salió un dato
    /// cuando se consultan filtros por provider o atribuciones.
    /// </summary>

    public class Provider
    {
        public int Id { get; set; }

        [MaxLength(30)]
        public required string Key { get; set; } // Ej: ECB, NBP

        [MaxLength(150)]
        public required string Name { get; set; }

        [MaxLength(10)]
        public string? CountryCode { get; set; }

        [MaxLength(10)]
        public string? PivotCurrency { get; set; }
    }
}
