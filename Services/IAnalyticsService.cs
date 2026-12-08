using Dompet.Api.DTOs;

namespace Dompet.Api.Services;

public interface IAnalyticsService
{
    Task<AnalyticsSummary> GetSummaryAsync(string userId, DateTime? from, DateTime? to, bool includeExcluded = false);
    Task<List<CategoryBreakdown>> GetByCategoryAsync(string userId, DateTime? from, DateTime? to, bool includeExcluded = false);
    Task<List<TrendPoint>> GetTrendAsync(string userId, DateTime? from, DateTime? to, bool includeExcluded = false);
    Task<List<WalletRecap>> GetWalletRecapAsync(string userId, DateTime? from, DateTime? to, bool includeExcluded = false);
    Task<ExcludedTotals> GetExcludedTotalsAsync(string userId, DateTime? from, DateTime? to);
}
