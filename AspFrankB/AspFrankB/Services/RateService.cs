using AspFrankB.Data;
using AspFrankB.DTOs;
using AspFrankB.Entity;
using AutoMapper;
using Microsoft.EntityFrameworkCore;

namespace AspFrankB.Services
{
    /// <summary>
    /// Resultado controlado para operaciones de creación/idempotencia de tasas.
    /// </summary>
    public sealed class CreateRateResultDto
    {
        public bool Created { get; init; }
        public string Message { get; init; } = string.Empty;
        public required ExchangeRateDto Rate { get; init; }
    }

    /// <summary>
    /// Resultado controlado para actualizaciones (por Id o por moneda base) sin lanzar excepciones en conflictos.
    /// </summary>
    public sealed class UpdateRateResultDto
    {
        public bool Updated { get; init; }
        public bool Conflict { get; init; }
        public bool NotFound { get; init; }
        public string Message { get; init; } = string.Empty;
    }

    /// <summary>
    /// Resultado controlado para conversión de montos sin lanzar excepciones en validaciones de entrada.
    /// </summary>
    public sealed class ConvertRateResultDto
    {
        public bool Success { get; init; }
        public bool InvalidAmount { get; init; }
        public bool NotFound { get; init; }
        public string Message { get; init; } = string.Empty;
        public RateConversionDto? Data { get; init; }
    }

    /// <summary>
    /// Servicio de aplicación que concentra las reglas de negocio de tasas:
    /// - Valida monedas distintas, tasas positivas y rangos de fecha coherentes.
    /// - Garantiza que existan las divisas en Currencies antes de insertar ExchangeRates (evita error de FK).
    /// - Evita duplicados en CreateOrGet, UpdateOrConflict, UpdateByBaseCurrencyOrConflict y SyncTimeSeriesAsync.
    /// - Calcula promedios, mínimos/máximos, comparaciones y conversiones.
    /// </summary>
    public class RateService : IRateService
    {
        private readonly AppDbContext _db;
        private readonly FrankfurterClient _fx;
        private readonly IMapper _mapper;

        public RateService(AppDbContext db, FrankfurterClient fx, IMapper mapper)
        {
            _db = db;
            _fx = fx;
            _mapper = mapper;
        }

        public async Task<List<ExchangeRateDto>> GetAllAsync(CancellationToken ct = default)
        {
            var items = await _db.ExchangeRates
                .AsNoTracking()
                .OrderByDescending(x => x.Date)
                .ThenByDescending(x => x.Id)
                .ToListAsync(ct);

            return _mapper.Map<List<ExchangeRateDto>>(items);
        }

        public async Task<ExchangeRateDto?> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var item = await _db.ExchangeRates
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            return item is null ? null : _mapper.Map<ExchangeRateDto>(item);
        }

        public async Task<CreateRateResultDto> CreateOrGetAsync(CreateExchangeRateDto dto, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(dto.BaseCurrency ?? string.Empty);
            var targetSym = NormalizeCode(dto.TargetCurrency ?? string.Empty);
            var providerKey = NormalizeOptionalCode(dto.ProviderKey);
            var rateDate = dto.Date == default ? DateTime.UtcNow.Date : dto.Date.Date;

            if (string.IsNullOrWhiteSpace(baseSym) || string.IsNullOrWhiteSpace(targetSym))
            {
                return new CreateRateResultDto
                {
                    Created = false,
                    Message = "La moneda base y la moneda destino son obligatorias.",
                    Rate = new ExchangeRateDto
                    {
                        BaseCurrency = baseSym,
                        TargetCurrency = targetSym,
                        Rate = dto.Rate,
                        Date = rateDate,
                        ProviderKey = providerKey
                    }
                };
            }

            if (string.Equals(baseSym, targetSym, StringComparison.OrdinalIgnoreCase))
            {
                return new CreateRateResultDto
                {
                    Created = false,
                    Message = "La moneda base y la moneda destino no pueden ser iguales.",
                    Rate = new ExchangeRateDto
                    {
                        BaseCurrency = baseSym,
                        TargetCurrency = targetSym,
                        Rate = dto.Rate,
                        Date = rateDate,
                        ProviderKey = providerKey
                    }
                };
            }

            if (dto.Rate <= 0)
            {
                return new CreateRateResultDto
                {
                    Created = false,
                    Message = "La tasa de cambio debe ser mayor que cero.",
                    Rate = new ExchangeRateDto
                    {
                        BaseCurrency = baseSym,
                        TargetCurrency = targetSym,
                        Rate = dto.Rate,
                        Date = rateDate,
                        ProviderKey = providerKey
                    }
                };
            }

            var existing = await _db.ExchangeRates
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.BaseCurrency == baseSym &&
                    x.TargetCurrency == targetSym &&
                    x.Date == rateDate &&
                    x.ProviderKey == providerKey, ct);

            if (existing is not null)
            {
                return new CreateRateResultDto
                {
                    Created = false,
                    Message = $"La tasa {baseSym}->{targetSym} para {rateDate:yyyy-MM-dd} (proveedor: {providerKey ?? "ninguno"}) ya existía; no se duplicó.",
                    Rate = _mapper.Map<ExchangeRateDto>(existing)
                };
            }

            await EnsureCurrenciesExistAsync([baseSym, targetSym], ct);
            if (providerKey is not null)
                await EnsureProviderExistsAsync(providerKey, ct);

            var entity = _mapper.Map<ExchangeRate>(dto);
            entity.BaseCurrency = baseSym;
            entity.TargetCurrency = targetSym;
            entity.ProviderKey = providerKey;
            entity.Date = rateDate;

            _db.ExchangeRates.Add(entity);

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                var raced = await _db.ExchangeRates
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.BaseCurrency == baseSym &&
                        x.TargetCurrency == targetSym &&
                        x.Date == rateDate &&
                        x.ProviderKey == providerKey, ct);

                if (raced is not null)
                {
                    return new CreateRateResultDto
                    {
                        Created = false,
                        Message = $"La tasa {baseSym}->{targetSym} para {rateDate:yyyy-MM-dd} (proveedor: {providerKey ?? "ninguno"}) ya existía; no se duplicó.",
                        Rate = _mapper.Map<ExchangeRateDto>(raced)
                    };
                }

                throw;
            }

            return new CreateRateResultDto
            {
                Created = true,
                Message = "Tasa creada correctamente.",
                Rate = _mapper.Map<ExchangeRateDto>(entity)
            };
        }

        public async Task<ExchangeRateDto> CreateAsync(CreateExchangeRateDto dto, CancellationToken ct = default)
        {
            var result = await CreateOrGetAsync(dto, ct);
            if (!result.Created && result.Rate.Id <= 0)
                throw new ArgumentException(result.Message);

            return result.Rate;
        }

        public async Task<UpdateRateResultDto> UpdateOrConflictAsync(int id, CreateExchangeRateDto dto, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(dto.BaseCurrency ?? string.Empty);
            var targetSym = NormalizeCode(dto.TargetCurrency ?? string.Empty);
            var providerKey = NormalizeOptionalCode(dto.ProviderKey);

            if (string.IsNullOrWhiteSpace(baseSym) || string.IsNullOrWhiteSpace(targetSym))
                return new UpdateRateResultDto { Message = "La moneda base y la moneda destino son obligatorias." };

            if (string.Equals(baseSym, targetSym, StringComparison.OrdinalIgnoreCase))
                return new UpdateRateResultDto { Message = "La moneda base y la moneda destino no pueden ser iguales." };

            if (dto.Rate <= 0)
                return new UpdateRateResultDto { Message = "La tasa de cambio debe ser mayor que cero." };

            var entity = await _db.ExchangeRates.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (entity is null)
                return new UpdateRateResultDto { NotFound = true, Message = $"No se encontró la tasa con Id {id}." };

            var rateDate = dto.Date == default ? entity.Date : dto.Date.Date;

            var conflict = await _db.ExchangeRates.AnyAsync(x =>
                x.Id != id &&
                x.BaseCurrency == baseSym &&
                x.TargetCurrency == targetSym &&
                x.Date == rateDate &&
                x.ProviderKey == providerKey, ct);

            if (conflict)
            {
                return new UpdateRateResultDto
                {
                    Conflict = true,
                    Message = $"Ya existe otra tasa para {baseSym}->{targetSym} en {rateDate:yyyy-MM-dd} (proveedor: {providerKey ?? "ninguno"})."
                };
            }

            await EnsureCurrenciesExistAsync([baseSym, targetSym], ct);
            if (providerKey is not null)
                await EnsureProviderExistsAsync(providerKey, ct);

            entity.BaseCurrency = baseSym;
            entity.TargetCurrency = targetSym;
            entity.Rate = dto.Rate;
            entity.Date = rateDate;
            entity.ProviderKey = providerKey;

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return new UpdateRateResultDto
                {
                    Conflict = true,
                    Message = $"Conflicto al actualizar la tasa {baseSym}->{targetSym} en {rateDate:yyyy-MM-dd} (posible duplicado)."
                };
            }

            return new UpdateRateResultDto
            {
                Updated = true,
                Message = "Actualizado correctamente."
            };
        }

        public async Task<bool> UpdateAsync(int id, CreateExchangeRateDto dto, CancellationToken ct = default)
        {
            var result = await UpdateOrConflictAsync(id, dto, ct);
            if (result.NotFound) return false;
            if (result.Conflict) throw new InvalidOperationException(result.Message);
            if (!result.Updated) throw new ArgumentException(result.Message);
            return true;
        }

        public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
        {
            var entity = await _db.ExchangeRates.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (entity is null) return false;

            _db.ExchangeRates.Remove(entity);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        public async Task<List<ExchangeRateDto>> GetByBaseCurrencyAsync(string baseCurrency, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(baseCurrency);
            var items = await _db.ExchangeRates
                .AsNoTracking()
                .Where(x => x.BaseCurrency == baseSym)
                .OrderByDescending(x => x.Date)
                .ToListAsync(ct);

            return _mapper.Map<List<ExchangeRateDto>>(items);
        }

        public async Task<UpdateRateResultDto> UpdateByBaseCurrencyOrConflictAsync(
            string baseCurrency,
            CreateExchangeRateDto dto,
            CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(baseCurrency ?? string.Empty);
            if (string.IsNullOrWhiteSpace(baseSym))
                return new UpdateRateResultDto { Message = "La moneda base de origen es obligatoria." };

            var newBase = NormalizeCode(dto.BaseCurrency ?? string.Empty);
            var newTarget = NormalizeCode(dto.TargetCurrency ?? string.Empty);
            var targetProvider = NormalizeOptionalCode(dto.ProviderKey);

            if (string.IsNullOrWhiteSpace(newBase) || string.IsNullOrWhiteSpace(newTarget))
                return new UpdateRateResultDto { Message = "La moneda base y la moneda destino son obligatorias." };

            var isAnyTarget = string.Equals(newTarget, "ANY", StringComparison.OrdinalIgnoreCase);
            if (!isAnyTarget && string.Equals(newBase, newTarget, StringComparison.OrdinalIgnoreCase))
                return new UpdateRateResultDto { Message = "La moneda base y la moneda destino no pueden ser iguales." };

            var records = await _db.ExchangeRates
                .Where(x => x.BaseCurrency == baseSym)
                .OrderBy(x => x.Date)
                .ToListAsync(ct);

            if (records.Count == 0)
                return new UpdateRateResultDto { NotFound = true, Message = $"No se encontraron tasas para {baseSym}." };

            var symbolsToEnsure = new List<string> { newBase };
            if (!isAnyTarget)
                symbolsToEnsure.Add(newTarget);

            await EnsureCurrenciesExistAsync(symbolsToEnsure, ct);
            if (targetProvider is not null)
                await EnsureProviderExistsAsync(targetProvider, ct);

            var seenInBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var r in records)
            {
                var nextTarget = !isAnyTarget ? newTarget : r.TargetCurrency;
                if (string.Equals(newBase, nextTarget, StringComparison.OrdinalIgnoreCase))
                {
                    return new UpdateRateResultDto
                    {
                        Message = $"No se puede actualizar {r.BaseCurrency}->{r.TargetCurrency} a {newBase}->{nextTarget} (monedas iguales)."
                    };
                }

                var nextDate = dto.Date != default ? dto.Date.Date : r.Date;
                var nextProvider = dto.ProviderKey is not null ? targetProvider : r.ProviderKey;

                var batchKey = $"{newBase}|{nextTarget}|{nextDate:yyyy-MM-dd}|{nextProvider ?? ""}";
                if (!seenInBatch.Add(batchKey))
                {
                    return new UpdateRateResultDto
                    {
                        Conflict = true,
                        Message = $"La actualización masiva colisiona en la misma fecha ({nextDate:yyyy-MM-dd}) para {newBase}->{nextTarget}."
                    };
                }

                var conflict = await _db.ExchangeRates.AnyAsync(x =>
                    x.Id != r.Id &&
                    x.BaseCurrency == newBase &&
                    x.TargetCurrency == nextTarget &&
                    x.Date == nextDate &&
                    x.ProviderKey == nextProvider, ct);

                if (conflict)
                {
                    return new UpdateRateResultDto
                    {
                        Conflict = true,
                        Message = $"Ya existe una tasa para {newBase}->{nextTarget} en {nextDate:yyyy-MM-dd} (proveedor: {nextProvider ?? "ninguno"})."
                    };
                }

                r.BaseCurrency = newBase;
                r.TargetCurrency = nextTarget;
                if (dto.Rate > 0) r.Rate = dto.Rate;
                r.Date = nextDate;
                r.ProviderKey = nextProvider;
            }

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return new UpdateRateResultDto
                {
                    Conflict = true,
                    Message = $"Conflicto al actualizar masivamente las tasas de {baseSym} (posible duplicado)."
                };
            }

            return new UpdateRateResultDto
            {
                Updated = true,
                Message = $"Tasas para {baseSym} actualizadas ({records.Count} registros)."
            };
        }

        public async Task<bool> UpdateByBaseCurrencyAsync(string baseCurrency, CreateExchangeRateDto dto, CancellationToken ct = default)
        {
            var result = await UpdateByBaseCurrencyOrConflictAsync(baseCurrency, dto, ct);
            if (result.NotFound) return false;
            if (result.Conflict) throw new InvalidOperationException(result.Message);
            if (!result.Updated) throw new ArgumentException(result.Message);
            return true;
        }

        public async Task<bool> DeleteByBaseCurrencyAsync(string baseCurrency, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(baseCurrency);
            var deleted = await _db.ExchangeRates
                .Where(x => x.BaseCurrency == baseSym)
                .ExecuteDeleteAsync(ct);

            return deleted > 0;
        }

        public async Task<int> SyncTimeSeriesAsync(
            string baseCurrency,
            DateTime start,
            DateTime end,
            string? quotes = null,
            string? group = null,
            string? providers = null,
            CancellationToken ct = default)
        {
            if (end.Date < start.Date)
                throw new ArgumentException("La fecha 'end' no puede ser menor que 'start'.");

            var baseSym = NormalizeCode(baseCurrency);
            var items = await _fx.GetRatesAsync(
                @base: baseSym,
                quotes: quotes,
                from: start.Date,
                to: end.Date,
                group: group,
                providers: providers,
                ct: ct);

            if (items.Count == 0) return 0;

            var providerKey = NormalizeOptionalCode(providers);
            var symbols = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { baseSym };
            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.Base)) symbols.Add(NormalizeCode(item.Base));
                if (!string.IsNullOrWhiteSpace(item.Quote)) symbols.Add(NormalizeCode(item.Quote));
            }

            await EnsureCurrenciesExistAsync(symbols, ct);
            if (providerKey is not null)
                await EnsureProviderExistsAsync(providerKey, ct);

            var existingKeys = await _db.ExchangeRates
                .AsNoTracking()
                .Where(x => x.BaseCurrency == baseSym && x.Date >= start.Date && x.Date <= end.Date && x.ProviderKey == providerKey)
                .Select(x => new { x.BaseCurrency, x.TargetCurrency, x.Date, x.ProviderKey })
                .ToListAsync(ct);

            var existingSet = existingKeys
                .Select(k => $"{k.BaseCurrency}|{k.TargetCurrency}|{k.Date:yyyy-MM-dd}|{k.ProviderKey ?? ""}")
                .ToHashSet();

            var toInsert = new List<ExchangeRate>();
            foreach (var item in items)
            {
                if (!DateTime.TryParse(item.Date, out var parsedDate)) continue;
                var itemBase = NormalizeCode(item.Base);
                var itemQuote = NormalizeCode(item.Quote);
                if (itemBase == itemQuote || item.Rate <= 0) continue;

                var key = $"{itemBase}|{itemQuote}|{parsedDate.Date:yyyy-MM-dd}|{providerKey ?? ""}";
                if (!existingSet.Add(key)) continue;

                toInsert.Add(new ExchangeRate
                {
                    BaseCurrency = itemBase,
                    TargetCurrency = itemQuote,
                    Rate = item.Rate,
                    Date = parsedDate.Date,
                    ProviderKey = providerKey
                });
            }

            if (toInsert.Count == 0) return 0;

            _db.ExchangeRates.AddRange(toInsert);
            await _db.SaveChangesAsync(ct);
            return toInsert.Count;
        }

        public async Task<RateAverageDto> GetAverageAsync(string baseCur, string targetCur, DateTime start, DateTime end, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(baseCur);
            var targetSym = NormalizeCode(targetCur);

            var rates = await _db.ExchangeRates
                .AsNoTracking()
                .Where(x => x.BaseCurrency == baseSym && x.TargetCurrency == targetSym && x.Date >= start.Date && x.Date <= end.Date)
                .Select(x => x.Rate)
                .ToListAsync(ct);

            return new RateAverageDto
            {
                BaseCurrency = baseSym,
                TargetCurrency = targetSym,
                StartDate = start.Date,
                EndDate = end.Date,
                SampleCount = rates.Count,
                Average = rates.Count == 0 ? 0m : Math.Round(rates.Average(), 6)
            };
        }

        public async Task<RateMinMaxDto> GetMinMaxAsync(string baseCur, string targetCur, DateTime start, DateTime end, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(baseCur);
            var targetSym = NormalizeCode(targetCur);

            var rows = await _db.ExchangeRates
                .AsNoTracking()
                .Where(x => x.BaseCurrency == baseSym && x.TargetCurrency == targetSym && x.Date >= start.Date && x.Date <= end.Date)
                .OrderBy(x => x.Date)
                .Select(x => new { x.Rate, x.Date })
                .ToListAsync(ct);

            if (rows.Count == 0)
            {
                return new RateMinMaxDto
                {
                    BaseCurrency = baseSym,
                    TargetCurrency = targetSym,
                    StartDate = start.Date,
                    EndDate = end.Date
                };
            }

            var minRow = rows.MinBy(r => r.Rate)!;
            var maxRow = rows.MaxBy(r => r.Rate)!;

            return new RateMinMaxDto
            {
                BaseCurrency = baseSym,
                TargetCurrency = targetSym,
                StartDate = start.Date,
                EndDate = end.Date,
                Min = minRow.Rate,
                MinDate = minRow.Date,
                Max = maxRow.Rate,
                MaxDate = maxRow.Date
            };
        }

        public async Task<RateComparisonDto?> CompareAsync(string baseCur, string targetCur, DateTime previousDate, DateTime currentDate, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(baseCur);
            var targetSym = NormalizeCode(targetCur);

            var prev = await _db.ExchangeRates.AsNoTracking()
                .FirstOrDefaultAsync(x => x.BaseCurrency == baseSym && x.TargetCurrency == targetSym && x.Date == previousDate.Date, ct);
            var curr = await _db.ExchangeRates.AsNoTracking()
                .FirstOrDefaultAsync(x => x.BaseCurrency == baseSym && x.TargetCurrency == targetSym && x.Date == currentDate.Date, ct);

            if (prev is null || curr is null || prev.Rate == 0) return null;

            var absChange = curr.Rate - prev.Rate;
            var pctChange = (absChange / prev.Rate) * 100m;

            return new RateComparisonDto
            {
                BaseCurrency = baseSym,
                TargetCurrency = targetSym,
                PreviousDate = prev.Date,
                PreviousRate = prev.Rate,
                CurrentDate = curr.Date,
                CurrentRate = curr.Rate,
                AbsoluteChange = Math.Round(absChange, 6),
                PercentageChange = Math.Round(pctChange, 4)
            };
        }

        public async Task<ConvertRateResultDto> ConvertOrValidateAsync(
            string baseCur,
            string targetCur,
            decimal amount,
            DateTime? date = null,
            CancellationToken ct = default)
        {
            if (amount <= 0)
            {
                return new ConvertRateResultDto
                {
                    InvalidAmount = true,
                    Message = "El monto a convertir debe ser mayor que cero."
                };
            }

            var baseSym = NormalizeCode(baseCur);
            var targetSym = NormalizeCode(targetCur);

            var query = _db.ExchangeRates.AsNoTracking()
                .Where(x => x.BaseCurrency == baseSym && x.TargetCurrency == targetSym);

            if (date.HasValue)
                query = query.Where(x => x.Date <= date.Value.Date);

            var rateRow = await query.OrderByDescending(x => x.Date).FirstOrDefaultAsync(ct);
            if (rateRow is null)
            {
                return new ConvertRateResultDto
                {
                    NotFound = true,
                    Message = "No se encontró tasa para el par solicitado."
                };
            }

            return new ConvertRateResultDto
            {
                Success = true,
                Message = "Conversión calculada correctamente.",
                Data = new RateConversionDto
                {
                    BaseCurrency = baseSym,
                    TargetCurrency = targetSym,
                    Amount = amount,
                    Rate = rateRow.Rate,
                    ConvertedAmount = Math.Round(amount * rateRow.Rate, 6),
                    Date = rateRow.Date
                }
            };
        }

        public async Task<RateConversionDto?> ConvertAsync(string baseCur, string targetCur, decimal amount, DateTime? date = null, CancellationToken ct = default)
        {
            var result = await ConvertOrValidateAsync(baseCur, targetCur, amount, date, ct);
            if (result.InvalidAmount)
                throw new ArgumentException(result.Message);

            return result.Data;
        }

        private async Task EnsureCurrenciesExistAsync(IEnumerable<string> symbols, CancellationToken ct)
        {
            var wanted = symbols.Select(NormalizeCode).Distinct().ToList();
            var existing = await _db.Currencies
                .Where(c => wanted.Contains(c.Symbol))
                .Select(c => c.Symbol)
                .ToListAsync(ct);

            var existingSet = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missing = wanted.Where(s => !existingSet.Contains(s))
                .Select(s => new Currency { Symbol = s, Name = s, IsActive = true })
                .ToList();

            if (missing.Count > 0)
            {
                _db.Currencies.AddRange(missing);
                await _db.SaveChangesAsync(ct);
            }
        }

        private async Task EnsureProviderExistsAsync(string providerKey, CancellationToken ct)
        {
            var exists = await _db.Providers.AnyAsync(p => p.Key == providerKey, ct);
            if (!exists)
            {
                _db.Providers.Add(new Provider { Key = providerKey, Name = providerKey });
                await _db.SaveChangesAsync(ct);
            }
        }

        public async Task<RateHistorySeriesDto> GetHistorySeriesAsync(string baseCur,string targetCur, DateTime start, DateTime end, bool autoSyncIfEmpty = false, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(baseCur);
            var targetSym = NormalizeCode(targetCur);
            var startDate = start.Date;
            var endDate = end.Date;

            var rows = await _db.ExchangeRates
                .AsNoTracking()
                .Where(x => x.BaseCurrency == baseSym
                         && x.TargetCurrency == targetSym
                         && x.Date >= startDate
                         && x.Date <= endDate)
                .OrderBy(x => x.Date)
                .ThenBy(x => x.Id)
                .Select(x => new RateHistoryPointDto
                {
                    Date = x.Date,
                    Rate = x.Rate,
                    ProviderKey = x.ProviderKey
                })
                .ToListAsync(ct);

            if (rows.Count == 0 && autoSyncIfEmpty && endDate >= startDate)
            {
                await SyncTimeSeriesAsync(baseSym, startDate, endDate, quotes: targetSym, ct: ct);

                rows = await _db.ExchangeRates
                    .AsNoTracking()
                    .Where(x => x.BaseCurrency == baseSym
                             && x.TargetCurrency == targetSym
                             && x.Date >= startDate
                             && x.Date <= endDate)
                    .OrderBy(x => x.Date)
                    .ThenBy(x => x.Id)
                    .Select(x => new RateHistoryPointDto
                    {
                        Date = x.Date,
                        Rate = x.Rate,
                        ProviderKey = x.ProviderKey
                    })
                    .ToListAsync(ct);
            }

            decimal? changePct = null;
            if (rows.Count >= 2 && rows[0].Rate != 0)
            {
                changePct = Math.Round(((rows[^1].Rate - rows[0].Rate) / rows[0].Rate) * 100m, 4);
            }

            return new RateHistorySeriesDto
            {
                BaseCurrency = baseSym,
                TargetCurrency = targetSym,
                StartDate = startDate,
                EndDate = endDate,
                Count = rows.Count,
                Min = rows.Count == 0 ? null : rows.Min(r => r.Rate),
                Max = rows.Count == 0 ? null : rows.Max(r => r.Rate),
                Average = rows.Count == 0 ? null : Math.Round(rows.Average(r => r.Rate), 6),
                ChangePercentage = changePct,
                Points = rows
            };
        }

        public async Task<BaseCurrencyOverviewDto> GetBaseOverviewAsync(string baseCur, string? quotes = null, CancellationToken ct = default)
        {
            var baseSym = NormalizeCode(baseCur);
            var wantedQuotes = string.IsNullOrWhiteSpace(quotes)
                ? null
                : quotes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(NormalizeCode)
                    .Where(q => q != baseSym)
                    .Distinct()
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var query = _db.ExchangeRates
                .AsNoTracking()
                .Where(x => x.BaseCurrency == baseSym && x.TargetCurrency != baseSym);

            if (wantedQuotes is { Count: > 0 })
                query = query.Where(x => wantedQuotes.Contains(x.TargetCurrency));

            var rows = await query
                .OrderByDescending(x => x.Date)
                .ThenByDescending(x => x.Id)
                .Select(x => new { x.TargetCurrency, x.Rate, x.Date })
                .ToListAsync(ct);

            var variations = rows
                .GroupBy(x => x.TargetCurrency)
                .Select(g =>
                {
                    var ordered = g.ToList();
                    var latest = ordered[0];
                    var previous = ordered.FirstOrDefault(r => r.Date < latest.Date);

                    decimal? absChange = previous is not null ? Math.Round(latest.Rate - previous.Rate, 6) : null;
                    decimal? pctChange = (previous is not null && previous.Rate != 0)
                        ? Math.Round(((latest.Rate - previous.Rate) / previous.Rate) * 100m, 4)
                        : null;

                    return new CurrencyVariationItemDto
                    {
                        TargetCurrency = g.Key,
                        LatestRate = latest.Rate,
                        LatestDate = latest.Date,
                        PreviousRate = previous?.Rate,
                        PreviousDate = previous?.Date,
                        AbsoluteChange = absChange,
                        PercentageChange = pctChange
                    };
                })
                .OrderBy(v => v.TargetCurrency)
                .ToList();

            var refDate = variations.Count > 0 ? variations.Max(v => v.LatestDate) : DateTime.UtcNow.Date;

            return new BaseCurrencyOverviewDto
            {
                BaseCurrency = baseSym,
                ReferenceDate = refDate,
                Variations = variations
            };
        }

        private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();
        private static string? NormalizeOptionalCode(string? code) =>
            string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();
    }
}