using System.Text.Json.Serialization;

namespace AspFrankB.Data
{
    /// <summary>
    /// Adaptador externo (salida) hacia la API pública de Frankfurter v2 (https://api.frankfurter.dev/v2/).
    /// Encapsula las llamadas HTTP y los modelos de respuesta planos (arrays de tasas, divisas y proveedores)
    /// para que el resto de la aplicación no dependa del formato JSON ni de las URLs externas.
    /// </summary>

    public class FrankfurterClient
    {
        private readonly HttpClient _http;

        public FrankfurterClient(HttpClient http)
        {
            _http = http;
        }

        // GET /v2/rates (últimos, fecha concreta, series from/to, quotes, group, providers)
        public async Task<List<FrankfurterRateItem>> GetRatesAsync(
            string? @base = null,
            string? quotes = null,
            DateTime? date = null,
            DateTime? from = null,
            DateTime? to = null,
            string? group = null,
            string? providers = null,
            bool expandProviders = false,
            CancellationToken ct = default)
        {
            var query = new List<string>();

            if (!string.IsNullOrWhiteSpace(@base))
                query.Add($"base={Uri.EscapeDataString(@base.Trim().ToLowerInvariant())}");
            if (!string.IsNullOrWhiteSpace(quotes))
                query.Add($"quotes={Uri.EscapeDataString(quotes.Trim().ToLowerInvariant())}");
            if (date.HasValue)
                query.Add($"date={date.Value:yyyy-MM-dd}");
            if (from.HasValue)
                query.Add($"from={from.Value:yyyy-MM-dd}");
            if (to.HasValue)
                query.Add($"to={to.Value:yyyy-MM-dd}");
            if (!string.IsNullOrWhiteSpace(group))
                query.Add($"group={Uri.EscapeDataString(group.Trim().ToLowerInvariant())}");
            if (!string.IsNullOrWhiteSpace(providers))
                query.Add($"providers={Uri.EscapeDataString(providers.Trim().ToLowerInvariant())}");
            if (expandProviders)
                query.Add("expand=providers");

            var url = query.Count == 0 ? "rates" : $"rates?{string.Join("&", query)}";
            var response = await _http.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
                return [];

            return await response.Content.ReadFromJsonAsync<List<FrankfurterRateItem>>(cancellationToken: ct) ?? [];
        }

        // GET /v2/rate/{base}/{quote}
        public async Task<FrankfurterRateItem?> GetSingleRateAsync(
            string baseCurrency,
            string targetCurrency,
            DateTime? date = null,
            string? providers = null,
            CancellationToken ct = default)
        {
            var url = $"rate/{Uri.EscapeDataString(baseCurrency.ToLowerInvariant())}/{Uri.EscapeDataString(targetCurrency.ToLowerInvariant())}";
            var query = new List<string>();
            if (date.HasValue) query.Add($"date={date.Value:yyyy-MM-dd}");
            if (!string.IsNullOrWhiteSpace(providers)) query.Add($"providers={Uri.EscapeDataString(providers.ToLowerInvariant())}");
            if (query.Count > 0) url += $"?{string.Join("&", query)}";

            var response = await _http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) return null;

            return await response.Content.ReadFromJsonAsync<FrankfurterRateItem>(cancellationToken: ct);
        }

        // GET /v2/currencies
        public async Task<List<FrankfurterCurrencyItem>> GetCurrenciesAsync(string? scope = null, CancellationToken ct = default)
        {
            var url = string.IsNullOrWhiteSpace(scope) ? "currencies" : $"currencies?scope={Uri.EscapeDataString(scope)}";
            var response = await _http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) return [];

            return await response.Content.ReadFromJsonAsync<List<FrankfurterCurrencyItem>>(cancellationToken: ct) ?? [];
        }

        // GET /v2/providers
        public async Task<List<FrankfurterProviderItem>> GetProvidersAsync(CancellationToken ct = default)
        {
            var response = await _http.GetAsync("providers", ct);
            if (!response.IsSuccessStatusCode) return [];

            return await response.Content.ReadFromJsonAsync<List<FrankfurterProviderItem>>(cancellationToken: ct) ?? [];
        }
    }

    public sealed class FrankfurterRateItem
    {
        public string Date { get; set; } = string.Empty;
        public string Base { get; set; } = string.Empty;
        public string Quote { get; set; } = string.Empty;
        public decimal Rate { get; set; }
        public List<FrankfurterProviderAttribution>? Providers { get; set; }
    }

    public sealed class FrankfurterProviderAttribution
    {
        public string Key { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public decimal Rate { get; set; }
        public bool Excluded { get; set; }
    }

    public sealed class FrankfurterCurrencyItem
    {
        [JsonPropertyName("iso_code")]
        public string IsoCode { get; set; } = string.Empty;

        [JsonPropertyName("iso_numeric")]
        public string? IsoNumeric { get; set; }

        public string Name { get; set; } = string.Empty;
        public string? Symbol { get; set; }

        [JsonPropertyName("subunit_to_unit")]
        public int SubunitToUnit { get; set; } = 100;
    }

    public sealed class FrankfurterProviderItem
    {
        public string Key { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("country_code")]
        public string? CountryCode { get; set; }

        [JsonPropertyName("rate_type")]
        public string? RateType { get; set; }

        [JsonPropertyName("pivot_currency")]
        public string? PivotCurrency { get; set; }
    }
}