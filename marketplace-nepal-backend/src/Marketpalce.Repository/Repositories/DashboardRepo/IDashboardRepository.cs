using System.Collections.Generic;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.DashboardRepo
{
    public interface IDashboardRepository
    {
        Task TrackVisitAsync(string pagePath, string? ip, long? userId);
        Task<dynamic?> GetAdminCountsAsync();
        Task<(int PendingCreditRequests, int TotalCreditRequests)> GetCreditRequestCountsAsync();
        Task<List<(int Yr, int Mo, decimal Total)>> GetAdminMonthlySalesAsync();
        Task<List<dynamic>> GetAdminRecentOrdersAsync();
        Task<dynamic?> GetCompanyCountsAsync(long companyId);
        Task<List<(int Yr, int Mo, decimal Total)>> GetCompanyMonthlySalesAsync(long companyId);
        Task<List<dynamic>> GetCompanyRecentOrdersAsync(long companyId);
        Task<List<dynamic>> GetLatestCategoryRequestsAsync(long companyId);
    }
}
