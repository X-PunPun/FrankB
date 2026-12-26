using AspFrankB.Entity;
using Microsoft.EntityFrameworkCore;

namespace AspFrankB.Data
{
    /// <summary>
    /// Puente entre el código C# y SQL Server mediante Entity Framework Core.
    /// Aquí se definen las tablas y las reglas de integridad:
    /// - Índices únicos en Symbol y Key para evitar catálogos duplicados.
    /// - Relaciones por clave alterna (Symbol / Key) con Restrict/SetNull para evitar borrados en cascada accidentales.
    /// - Índice único compuesto en ExchangeRates para no duplicar el mismo par, fecha y proveedor al sincronizar.
    /// </summary>

    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Currency> Currencies => Set<Currency>();
        public DbSet<Provider> Providers => Set<Provider>();
        public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Currency: Symbol único como clave alterna para relaciones
            modelBuilder.Entity<Currency>(entity =>
            {
                entity.HasIndex(c => c.Symbol).IsUnique();
                entity.Property(c => c.Symbol).HasMaxLength(10).IsRequired();
                entity.Property(c => c.Name).HasMaxLength(120).IsRequired();
            });

            // Provider: Key única como clave alterna
            modelBuilder.Entity<Provider>(entity =>
            {
                entity.HasIndex(p => p.Key).IsUnique();
                entity.Property(p => p.Key).HasMaxLength(30).IsRequired();
                entity.Property(p => p.Name).HasMaxLength(150).IsRequired();
            });

            // ExchangeRate: precisión financiera, FK y prevención de duplicados
            modelBuilder.Entity<ExchangeRate>(entity =>
            {
                entity.Property(e => e.Rate).HasColumnType("decimal(18, 6)");

                entity.HasOne(e => e.BaseCurrencyObj)
                    .WithMany(c => c.RatesFrom)
                    .HasForeignKey(e => e.BaseCurrency)
                    .HasPrincipalKey(c => c.Symbol)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.TargetCurrencyObj)
                    .WithMany(c => c.RatesTo)
                    .HasForeignKey(e => e.TargetCurrency)
                    .HasPrincipalKey(c => c.Symbol)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.ProviderObj)
                    .WithMany()
                    .HasForeignKey(e => e.ProviderKey)
                    .HasPrincipalKey(p => p.Key)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.SetNull);

                // Evita duplicar el mismo par, fecha y fuente al sincronizar
                entity.HasIndex(e => new { e.BaseCurrency, e.TargetCurrency, e.Date, e.ProviderKey })
                    .IsUnique();
            });
        }
    }
}