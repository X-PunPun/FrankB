using AspFrankB.DTOs;

namespace AspFrankB.Services
{
    /// <summary>
    /// Contrato de aplicación para gestionar tasas de cambio:
    /// - CRUD por Id y por moneda base (alineado con tu colección de Postman).
    /// - Sincronización histórica y catálogo desde Frankfurter v2.
    /// - Cálculos y comparaciones (promedio, min/max, variación porcentual, conversión).
    /// </summary>
    public interface IRateService
    {
        // CRUD básico
        Task<List<ExchangeRateDto>> GetAllAsync(CancellationToken ct = default);
        Task<ExchangeRateDto?> GetByIdAsync(int id, CancellationToken ct = default);
        Task<ExchangeRateDto> CreateAsync(CreateExchangeRateDto dto, CancellationToken ct = default);
        Task<CreateRateResultDto> CreateOrGetAsync(CreateExchangeRateDto dto, CancellationToken ct = default);
        Task<bool> UpdateAsync(int id, CreateExchangeRateDto dto, CancellationToken ct = default);
        Task<UpdateRateResultDto> UpdateOrConflictAsync(int id, CreateExchangeRateDto dto, CancellationToken ct = default);
        Task<bool> DeleteAsync(int id, CancellationToken ct = default);

        // Operaciones por moneda base
        Task<List<ExchangeRateDto>> GetByBaseCurrencyAsync(string baseCurrency, CancellationToken ct = default);
        Task<bool> UpdateByBaseCurrencyAsync(string baseCurrency, CreateExchangeRateDto dto, CancellationToken ct = default);
        Task<UpdateRateResultDto> UpdateByBaseCurrencyOrConflictAsync(string baseCurrency, CreateExchangeRateDto dto, CancellationToken ct = default);
        Task<bool> DeleteByBaseCurrencyAsync(string baseCurrency, CancellationToken ct = default);

        // Extracción / sincronización desde Frankfurter v2
        Task<int> SyncTimeSeriesAsync(
            string baseCurrency,
            DateTime start,
            DateTime end,
            string? quotes = null,
            string? group = null,
            string? providers = null,
            CancellationToken ct = default);

        // Cálculos y comparaciones
        Task<RateAverageDto> GetAverageAsync(string baseCur, string targetCur, DateTime start, DateTime end, CancellationToken ct = default);
        Task<RateMinMaxDto> GetMinMaxAsync(string baseCur, string targetCur, DateTime start, DateTime end, CancellationToken ct = default);
        Task<RateComparisonDto?> CompareAsync(string baseCur, string targetCur, DateTime previousDate, DateTime currentDate, CancellationToken ct = default);
        Task<RateConversionDto?> ConvertAsync(string baseCur, string targetCur, decimal amount, DateTime? date = null, CancellationToken ct = default);

        Task<ConvertRateResultDto> ConvertOrValidateAsync(
            string baseCur,
            string targetCur,
            decimal amount,
            DateTime? date = null,
            CancellationToken ct = default);

        Task<RateHistorySeriesDto> GetHistorySeriesAsync(
            string baseCur,
            string targetCur,
            DateTime start,
            DateTime end,
            bool autoSyncIfEmpty = false,
            CancellationToken ct = default);

        Task<BaseCurrencyOverviewDto> GetBaseOverviewAsync(
            string baseCur,
            string? quotes = null,
            CancellationToken ct = default);
    }
}