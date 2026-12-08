using System.Security.Claims;
using Dompet.Api.DTOs;
using Dompet.Api.Models;
using Dompet.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dompet.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/transactions")]
public class TransactionsController : ControllerBase
{
    private readonly ITransactionService _transactions;
    public TransactionsController(ITransactionService transactions) => _transactions = transactions;

    private string UserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();

    [HttpGet]
    public async Task<ActionResult<PageResult<TransactionDto>>> Get(
        [FromQuery] string? dateFrom,
        [FromQuery] string? dateTo,
        [FromQuery] int? categoryId,
        [FromQuery] int? walletId,
        [FromQuery] TransactionType? type,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        // Tanggal tanpa offset dibaca sebagai waktu lokal (WITA), bukan UTC.
        DateTime? from = null, to = null;
        if (!string.IsNullOrWhiteSpace(dateFrom))
        {
            if (!DateRange.TryParse(dateFrom, out var f)) return BadRequest(new { error = "dateFrom tidak valid" });
            from = f;
        }
        if (!string.IsNullOrWhiteSpace(dateTo))
        {
            if (!DateRange.TryParse(dateTo, out var t)) return BadRequest(new { error = "dateTo tidak valid" });
            // dateTo diperlakukan sebagai tanggal batas: ambil sampai akhir hari tersebut.
            to = DateRange.EndOfLocalDay(t).AddTicks(-1);
        }

        return Ok(await _transactions.GetTransactionsAsync(UserId, from, to, categoryId, walletId, type, page, pageSize));
    }

    [HttpPost]
    public async Task<ActionResult<TransactionDto>> Create([FromBody] TransactionRequest request)
    {
        var (data, error) = await _transactions.CreateTransactionAsync(UserId, request);
        if (error is not null) return BadRequest(new { error });
        return CreatedAtAction(nameof(Get), new { id = data!.Id }, data);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TransactionDto>> Update(int id, [FromBody] TransactionRequest request)
    {
        var (data, error) = await _transactions.UpdateTransactionAsync(UserId, id, request);
        if (error is not null) return BadRequest(new { error });
        return data is null ? NotFound() : Ok(data);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) =>
        await _transactions.DeleteTransactionAsync(UserId, id) ? NoContent() : NotFound();
}
