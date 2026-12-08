using System.Security.Claims;
using Dompet.Api.DTOs;
using Dompet.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dompet.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/analytics")]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analytics;
    public AnalyticsController(IAnalyticsService analytics) => _analytics = analytics;

    private string UserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();

    private bool TryRange(string? from, string? to, out DateTime? f, out DateTime? t, out BadRequestObjectResult? bad)
    {
        f = null; t = null; bad = null;
        if (!string.IsNullOrWhiteSpace(from))
        {
            if (!DateRange.TryParse(from, out var pf)) { bad = BadRequest(new { error = "from tidak valid" }); return false; }
            f = pf;
        }
        if (!string.IsNullOrWhiteSpace(to))
        {
            if (!DateRange.TryParse(to, out var pt)) { bad = BadRequest(new { error = "to tidak valid" }); return false; }
            t = pt;
        }
        return true;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<AnalyticsSummary>> Summary(
        [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] bool includeExcluded = false)
    {
        if (!TryRange(from, to, out var f, out var t, out var bad)) return bad!;
        return Ok(await _analytics.GetSummaryAsync(UserId, f, t, includeExcluded));
    }

    [HttpGet("by-category")]
    public async Task<ActionResult<List<CategoryBreakdown>>> ByCategory(
        [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] bool includeExcluded = false)
    {
        if (!TryRange(from, to, out var f, out var t, out var bad)) return bad!;
        return Ok(await _analytics.GetByCategoryAsync(UserId, f, t, includeExcluded));
    }

    [HttpGet("trend")]
    public async Task<ActionResult<List<TrendPoint>>> Trend(
        [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] bool includeExcluded = false)
    {
        if (!TryRange(from, to, out var f, out var t, out var bad)) return bad!;
        return Ok(await _analytics.GetTrendAsync(UserId, f, t, includeExcluded));
    }

    [HttpGet("wallet-recap")]
    public async Task<ActionResult<List<WalletRecap>>> WalletRecap(
        [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] bool includeExcluded = false)
    {
        if (!TryRange(from, to, out var f, out var t, out var bad)) return bad!;
        return Ok(await _analytics.GetWalletRecapAsync(UserId, f, t, includeExcluded));
    }

    /// <summary>
    /// Total transaksi berkategori ExcludeFromReports pada periode ini.
    /// Dipakai UI untuk menampilkan "transfer internal: Rp X (tidak dihitung)".
    /// </summary>
    [HttpGet("excluded")]
    public async Task<ActionResult<ExcludedTotals>> Excluded([FromQuery] string? from, [FromQuery] string? to)
    {
        if (!TryRange(from, to, out var f, out var t, out var bad)) return bad!;
        return Ok(await _analytics.GetExcludedTotalsAsync(UserId, f, t));
    }
}
