using Marketplace.Model.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.AdvertisementRepo
{
    public interface IAdvertisementRepository
    {
        Task<long> CreateAsync(string companyType, long? companyId, string? note, bool showInNoticeBoard, bool showInBanner, string createdBy);
        Task AddImageAsync(long companyId, long? userId, string imageFileName, int advertisementId);
        Task<List<AdvertisementDto>> GetAllActiveAsync();
        Task<bool> ExistsAsync(long id);
        Task UpdateAsync(long id, string companyType, long? companyId, string? note, bool showInNoticeBoard, bool showInBanner);
        Task DeleteImagesAsync(int advertisementId, IEnumerable<string> imageFileNames);
        Task<List<AdvertisementDto>> GetFeedAsync(bool isAdmin, long companyId, string companyType);
        Task<bool> SoftDeleteAsync(long id);
    }
}
