using Marketplace.Model.Models;
using Microsoft.AspNetCore.Http;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.AdvertisementService
{
    public interface IAdvertisementService
    {
        Task<(bool Success, long AdvertisementId, string Message)> CreateAsync(
            string? companyType,
            long? companyId,
            string? note,
            bool showInNoticeBoard,
            bool showInBanner,
            List<IFormFile>? files,
            string adminEmail,
            long adminCompanyId,
            long adminUserId);

        Task<List<AdvertisementDto>> GetAllAsync();

        Task<(bool Found, string Message)> UpdateAsync(
            long id,
            string? companyType,
            long? companyId,
            string? note,
            bool showInNoticeBoard,
            bool showInBanner,
            List<string>? removeImages,
            List<IFormFile>? files,
            long adminCompanyId,
            long adminUserId);

        Task<(List<AdvertisementDto> NoticeBoard, List<AdvertisementDto> BannerAds, List<AdvertisementDto> DashboardAds)> GetFeedAsync(
            bool isAdmin,
            long companyId,
            string companyType);

        Task<bool> DeleteAsync(long id);
    }
}
