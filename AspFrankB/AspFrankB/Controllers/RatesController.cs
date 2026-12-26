using AspFrankB.DTOs;
using AspFrankB.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AspFrankB.Controllers
{
    /// <summary>
    /// Controlador principal de tasas de cambio (adaptador de entrada).
    /// Delega toda la lógica a IRateService y mantiene las rutas compatibles
    /// con la colección de Postman más cálculos de comparación y conversión.
    /// </summary>
    [Route("api/rates")]
    [ApiController]
    [Authorize]
    public class RatesController : ControllerBase
    {
        private readonly IRateService _service;

        public RatesController(IRateService service)
        {
            _service = service;
        }

        // CRUD básico
        [HttpGet]
        public async Task<IActionResult> GetAll(CancellationToken ct)
            => Ok(await _service.GetAllAsync(ct));

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            return item is null ? NotFound() : Ok(item);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateExchangeRateDto dto, CancellationToken ct)
        {
            var result = await _service.CreateOrGetAsync(dto, ct);

            if (!result.Created && result.Rate.Id <= 0)
                return BadRequest(new { created = false, message = result.Message, data = result.Rate });

            if (!result.Created)
                return Conflict(new { created = false, message = result.Message, data = result.Rate });

            return CreatedAtAction(nameof(GetById), new { id = result.Rate.Id }, new
            {
                created = true,
                message = result.Message,
                data = result.Rate
            });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] CreateExchangeRateDto dto, CancellationToken ct)
        {
            var result = await _service.UpdateOrConflictAsync(id, dto, ct);

            if (result.NotFound)
                return NotFound(new { updated = false, conflict = false, message = result.Message });

            if (result.Conflict)
                return Conflict(new { updated = false, conflict = true, message = result.Message });

            if (!result.Updated)
                return BadRequest(new { updated = false, conflict = false, message = result.Message });

            return Ok(new { updated = true, conflict = false, message = result.Message });
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var deleted = await _service.DeleteAsync(id, ct);
            return deleted ? Ok(new { message = "Eliminado correctamente" }) : NotFound();
        }

        // Operaciones por moneda base
        [HttpGet("currency/{baseCurrency}")]
        public async Task<IActionResult> GetByCurrency(string baseCurrency, CancellationToken ct)
            => Ok(await _service.GetByBaseCurrencyAsync(baseCurrency, ct));

        [HttpPut("currency/{baseCurrency}")]
        public async Task<IActionResult> UpdateByCurrency(string baseCurrency, [FromBody] CreateExchangeRateDto dto, CancellationToken ct)
        {
            var result = await _service.UpdateByBaseCurrencyOrConflictAsync(baseCurrency, dto, ct);

            if (result.NotFound)
                return NotFound(new { updated = false, conflict = false, message = result.Message });

            if (result.Conflict)
                return Conflict(new { updated = false, conflict = true, message = result.Message });

            if (!result.Updated)
                return BadRequest(new { updated = false, conflict = false, message = result.Message });

            return Ok(new { updated = true, conflict = false, message = result.Message });
        }

        [HttpDelete("currency/{baseCurrency}")]
        public async Task<IActionResult> DeleteByCurrency(string baseCurrency, CancellationToken ct)
        {
            var deleted = await _service.DeleteByBaseCurrencyAsync(baseCurrency, ct);
            return deleted
                ? Ok(new { message = $"Tasas para {baseCurrency} eliminadas" })
                : NotFound("No se encontraron tasas para esa moneda");
        }

        // Cálculos, comparaciones y conversión
        [HttpGet("average")]
        [AllowAnonymous]
        public async Task<IActionResult> GetAverage(
            [FromQuery] string baseCur,
            [FromQuery] string targetCur,
            [FromQuery] DateTime start,
            [FromQuery] DateTime end,
            CancellationToken ct)
            => Ok(await _service.GetAverageAsync(baseCur, targetCur, start, end, ct));

        [HttpGet("minmax")]
        [AllowAnonymous]
        public async Task<IActionResult> GetMinMax(
            [FromQuery] string baseCur,
            [FromQuery] string targetCur,
            [FromQuery] DateTime start,
            [FromQuery] DateTime end,
            CancellationToken ct)
            => Ok(await _service.GetMinMaxAsync(baseCur, targetCur, start, end, ct));

        [HttpGet("compare")]
        [AllowAnonymous]
        public async Task<IActionResult> Compare(
            [FromQuery] string baseCur,
            [FromQuery] string targetCur,
            [FromQuery] DateTime previousDate,
            [FromQuery] DateTime currentDate,
            CancellationToken ct)
        {
            var result = await _service.CompareAsync(baseCur, targetCur, previousDate, currentDate, ct);
            return result is null ? NotFound("No hay tasas registradas en ambas fechas.") : Ok(result);
        }

        [HttpGet("convert")]
        [AllowAnonymous]
        public async Task<IActionResult> Convert([FromQuery] string baseCur, [FromQuery] string targetCur, [FromQuery] decimal amount, [FromQuery] DateTime? date, CancellationToken ct)
        {
            var result = await _service.ConvertOrValidateAsync(baseCur, targetCur, amount, date, ct);
            if (result.InvalidAmount)
                return BadRequest(new { message = result.Message });
            if (result.NotFound || result.Data is null)
                return NotFound(new { message = result.Message });

            return Ok(result.Data);
        }

        [HttpGet("history")]
        [AllowAnonymous]
        public async Task<IActionResult> GetHistory([FromQuery] string baseCur, [FromQuery] string targetCur, [FromQuery] DateTime start, [FromQuery] DateTime end, [FromQuery] bool autoSyncIfEmpty = false, CancellationToken ct = default)
        {
            if (end.Date < start.Date)
                return BadRequest(new { message = "La fecha 'end' no puede ser menor que 'start'." });

            var series = await _service.GetHistorySeriesAsync(baseCur, targetCur, start, end, autoSyncIfEmpty, ct);
            return Ok(series);
        }

        [HttpGet("overview")]
        [AllowAnonymous]
        public async Task<IActionResult> GetOverview([FromQuery] string baseCur, [FromQuery] string? quotes, CancellationToken ct = default)
        {
            var overview = await _service.GetBaseOverviewAsync(baseCur, quotes, ct);
            return Ok(overview);
        }

        // Sincronización histórica desde Frankfurter v2
        [HttpPost("sync-history")]
        [AllowAnonymous]
        public async Task<IActionResult> SyncHistory(
            [FromQuery] string baseCurrency,
            [FromQuery] DateTime start,
            [FromQuery] DateTime end,
            [FromQuery] string? quotes,
            [FromQuery] string? group,
            [FromQuery] string? providers,
            CancellationToken ct)
        {
            var inserted = await _service.SyncTimeSeriesAsync(baseCurrency, start, end, quotes, group, providers, ct);
            return Ok(new { message = "Sincronización histórica completada.", inserted });
        }
    }
}