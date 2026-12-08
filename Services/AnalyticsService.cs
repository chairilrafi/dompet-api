using Dompet.Api.Data;
using Dompet.Api.DTOs;
using Dompet.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Dompet.Api.Services;

public class AnalyticsService : IAnalyticsService
{
    private readonly AppDbContext _db;
    public AnalyticsService(AppDbContext db) => _db = db;

    /// <summary>
    /// Rentang periode dalam UTC (inklusif di kedua ujung).
    /// Default = bulan berjalan menurut waktu lokal (WITA), bukan bulan UTC — supaya
    /// transaksi tanggal 1 pukul 00:00 lokal tidak terlempar ke bulan sebelumnya.
    /// </summary>
    private static (DateTime Start, DateTime End) ResolveRange(DateTime? from, DateTime? to)
    {
        var localNow = DateTime.UtcNow + DateRange.LocalOffset;
        var start = DateRange.LocalMonthStart(localNow.Year, localNow.Month);
        var end = DateRange.LocalMonthEnd(localNow.Year, localNow.Month).AddTicks(-1);

        if (from.HasValue && to.HasValue)
            return (from.Value, DateRange.EndOfLocalDay(to.Value).AddTicks(-1));
        if (from.HasValue)
            return (from.Value, end);
        if (to.HasValue)
            return (start, DateRange.EndOfLocalDay(to.Value).AddTicks(-1));

        return (start, end);
    }

    private static (DateTime Start, DateTime End) PreviousRange(DateTime start, DateTime end)
    {
        // Rentang sebelumnya dengan panjang sama, tepat sebelum periode berjalan.
        var ticks = end.Ticks - start.Ticks + 1;
        return (start.AddTicks(-ticks), start.AddTicks(-1));
    }

    private IQueryable<Transaction> Scoped(string userId, DateTime start, DateTime end, bool includeExcluded)
    {
        var q = _db.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.Date >= start && t.Date <= end);

        if (!includeExcluded)
            q = q.Where(t => !t.Category.ExcludeFromReports);

        return q;
    }

    public async Task<AnalyticsSummary> GetSummaryAsync(
        string userId, DateTime? from, DateTime? to, bool includeExcluded = false)
    {
        var (start, end) = ResolveRange(from, to);
        var (prevStart, prevEnd) = PreviousRange(start, end);

        var rows = await Scoped(userId, start, end, includeExcluded)
            .Select(t => new { t.Type, t.Amount })
            .ToListAsync();

        var prevRows = await Scoped(userId, prevStart, prevEnd, includeExcluded)
            .Select(t => new { t.Type, t.Amount })
            .ToListAsync();

        var income = rows.Where(r => r.Type == TransactionType.Income).Sum(r => r.Amount);
        var expense = rows.Where(r => r.Type == TransactionType.Expense).Sum(r => r.Amount);
        var prevIncome = prevRows.Where(r => r.Type == TransactionType.Income).Sum(r => r.Amount);
        var prevExpense = prevRows.Where(r => r.Type == TransactionType.Expense).Sum(r => r.Amount);

        return new AnalyticsSummary(income, expense, income - expense, prevIncome, prevExpense, prevIncome - prevExpense);
    }

    public async Task<List<CategoryBreakdown>> GetByCategoryAsync(
        string userId, DateTime? from, DateTime? to, bool includeExcluded = false)
    {
        var (start, end) = ResolveRange(from, to);
        var (prevStart, prevEnd) = PreviousRange(start, end);

        var rows = await Scoped(userId, start, end, includeExcluded)
            .Where(t => t.Type == TransactionType.Expense)
            .Select(t => new { t.Category.Id, t.Category.Name, t.Amount })
            .ToListAsync();

        var prevRows = await Scoped(userId, prevStart, prevEnd, includeExcluded)
            .Where(t => t.Type == TransactionType.Expense)
            .Select(t => new { t.Category.Name, t.Amount })
            .ToListAsync();

        var prevByName = prevRows
            .GroupBy(t => t.Name)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));

        return rows
            .GroupBy(t => new { t.Id, t.Name })
            .Select(g => new CategoryBreakdown(g.Key.Id, g.Key.Name, g.Sum(t => t.Amount), prevByName.GetValueOrDefault(g.Key.Name)))
            .OrderByDescending(x => x.Amount)
            .ToList();
    }

    public async Task<List<TrendPoint>> GetTrendAsync(
        string userId, DateTime? from, DateTime? to, bool includeExcluded = false)
    {
        var (start, end) = ResolveRange(from, to);
        if (start >= end) return new List<TrendPoint>();

        var rows = await Scoped(userId, start, end, includeExcluded)
            .Select(t => new { t.Type, t.Amount, t.Date })
            .ToListAsync();

        var offset = DateRange.LocalOffset;
        var isDaily = (end - start).TotalDays <= 31;
        var result = new List<TrendPoint>();

        if (isDaily)
        {
            var map = rows
                .GroupBy(t => (t.Date + offset).Date)
                .ToDictionary(
                    g => $"{g.Key.Year:D4}-{g.Key.Month:D2}-{g.Key.Day:D2}",
                    g => (Income: g.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount),
                          Expense: g.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount)));

            var firstDay = (start + offset).Date;
            var lastDay = (end + offset).Date;
            for (var d = firstDay; d <= lastDay; d = d.AddDays(1))
            {
                var key = $"{d.Year:D4}-{d.Month:D2}-{d.Day:D2}";
                var (income, expense) = map.TryGetValue(key, out var v) ? v : (0m, 0m);
                result.Add(new TrendPoint(key, income, expense));
            }
        }
        else
        {
            var map = rows
                .GroupBy(t => new { Year = (t.Date + offset).Year, Month = (t.Date + offset).Month })
                .ToDictionary(
                    g => $"{g.Key.Year:D4}-{g.Key.Month:D2}",
                    g => (Income: g.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount),
                          Expense: g.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount)));

            var first = (start + offset);
            var last = (end + offset);
            var cursor = new DateTime(first.Year, first.Month, 1);
            var lastMonth = new DateTime(last.Year, last.Month, 1);
            while (cursor <= lastMonth)
            {
                var key = $"{cursor.Year:D4}-{cursor.Month:D2}";
                var (income, expense) = map.TryGetValue(key, out var v) ? v : (0m, 0m);
                result.Add(new TrendPoint(key, income, expense));
                cursor = cursor.AddMonths(1);
            }
        }

        return result;
    }

    public async Task<List<WalletRecap>> GetWalletRecapAsync(
        string userId, DateTime? from, DateTime? to, bool includeExcluded = false)
    {
        var (start, end) = ResolveRange(from, to);

        var rows = await Scoped(userId, start, end, includeExcluded)
            .Select(t => new { t.Wallet.Id, t.Wallet.Name, t.Type, t.Amount })
            .ToListAsync();

        return rows
            .GroupBy(t => new { t.Id, t.Name })
            .Select(g => new WalletRecap(
                g.Key.Id,
                g.Key.Name,
                g.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount),
                g.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount),
                g.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount) -
                g.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount)))
            .OrderByDescending(x => x.Net)
            .ToList();
    }

    public async Task<ExcludedTotals> GetExcludedTotalsAsync(string userId, DateTime? from, DateTime? to)
    {
        var (start, end) = ResolveRange(from, to);

        var rows = await _db.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.Date >= start && t.Date <= end && t.Category.ExcludeFromReports)
            .Select(t => new { t.Type, t.Amount })
            .ToListAsync();

        var income = rows.Where(r => r.Type == TransactionType.Income).Sum(r => r.Amount);
        var expense = rows.Where(r => r.Type == TransactionType.Expense).Sum(r => r.Amount);
        return new ExcludedTotals(income, expense);
    }
}
