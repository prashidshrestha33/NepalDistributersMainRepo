using System.Threading.Tasks;

namespace Marketplace.Api.Services.DashboardService
{
    public interface IDashboardService
    {
        Task TrackVisitAsync(string pagePath, string? ip, long? userId);
        Task<object> GetSummaryAsync(bool isSuperAdmin, long companyId);
    }
}
