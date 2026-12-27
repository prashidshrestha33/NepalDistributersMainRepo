using Marketpalce.Repository.Repositories.DashboardRepo;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.DashboardService
{
    public class DashboardService : IDashboardService
    {
        private readonly IDashboardRepository _repo;

        public DashboardService(IDashboardRepository repo)
        {
            _repo = repo;
        }

        public async Task TrackVisitAsync(string pagePath, string? ip, long? userId)
        {
            try
            {
                await _repo.TrackVisitAsync(pagePath, ip, userId);
            }
            catch
            {
                // Non-fatal
            }
        }

        public async Task<object> GetSummaryAsync(bool isSuperAdmin, long companyId)
        {
            var now = DateTime.UtcNow;
            var months = Enumerable.Range(0, 12)
                .Select(i => now.AddMonths(-11 + i))
                .Select(d => new { d.Year, d.Month, Label = d.ToString("MMM") })
                .ToList();

            if (isSuperAdmin)
            {
                var counts = await _repo.GetAdminCountsAsync();
                var (pendingCreditRequests, totalCreditRequests) = await _repo.GetCreditRequestCountsAsync();
                var monthlyRaw = await _repo.GetAdminMonthlySalesAsync();
                var recentOrders = await _repo.GetAdminRecentOrdersAsync();

                var monthlySeries = months.Select(m => new
                {
                    label = m.Label,
                    amount = monthlyRaw.FirstOrDefault(r => r.Yr == m.Year && r.Mo == m.Month).Total
                }).ToList();

                return new
                {
                    isSuperAdmin = true,
                    stats = new
                    {
                        totalTransactions = (int)(counts?.TotalTransactions ?? 0),
                        pendingTransactions = (int)(counts?.PendingTransactions ?? 0),
                        totalSiteVisits = (int)(counts?.TotalSiteVisits ?? 0),
                        todaySiteVisits = (int)(counts?.TodaySiteVisits ?? 0),
                        todaysPurchaseRequests = (int)(counts?.TodaysPurchaseRequests ?? 0),
                        newRequestsCount = (int)(counts?.NewRequestsCount ?? 0),
                        pendingCreditRequests,
                        totalCreditRequests,
                        totalProducts = (int)(counts?.TotalProducts ?? 0),
                        totalCompanies = (int)(counts?.TotalCompanies ?? 0),
                        totalSuspendedCompanies = (int)(counts?.TotalSuspendedCompanies ?? 0),
                        totalRetailers = (int)(counts?.TotalRetailers ?? 0),
                        totalWholesalers = (int)(counts?.TotalWholesalers ?? 0),
                        totalManufacturers = (int)(counts?.TotalManufacturers ?? 0),
                        totalDealers = (int)(counts?.TotalDealers ?? 0),
                        totalSuccessfulTransactions = (int)(counts?.DealsClosed ?? 0),
                        quotesSent = (int)(counts?.QuotesSent ?? 0),
                        dealsClosed = (int)(counts?.DealsClosed ?? 0)
                    },
                    monthlySeries,
                    recentOrders,
                    latestCategoryRequests = Array.Empty<object>()
                };
            }

            var cCounts = await _repo.GetCompanyCountsAsync(companyId);
            var cMonthlyRaw = await _repo.GetCompanyMonthlySalesAsync(companyId);
            var cRecentOrders = await _repo.GetCompanyRecentOrdersAsync(companyId);
            var latestCategoryRequests = await _repo.GetLatestCategoryRequestsAsync(companyId);

            var cMonthlySeries = months.Select(m => new
            {
                label = m.Label,
                amount = cMonthlyRaw.FirstOrDefault(r => r.Yr == m.Year && r.Mo == m.Month).Total
            }).ToList();

            return new
            {
                isSuperAdmin = false,
                stats = new
                {
                    totalOrders = (int)(cCounts?.TotalOrders ?? 0),
                    totalDeals = (int)(cCounts?.TotalDeals ?? 0),
                    totalProducts = (int)(cCounts?.TotalProducts ?? 0),
                    creditPoints = Convert.ToDecimal(cCounts?.CreditPoints ?? 0),
                    quotesSent = (int)(cCounts?.QuotesSent ?? 0),
                    dealsClosed = (int)(cCounts?.DealsClosed ?? 0)
                },
                monthlySeries = cMonthlySeries,
                recentOrders = cRecentOrders,
                latestCategoryRequests
            };
        }
    }
}
