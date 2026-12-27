using Marketpalce.Repository.Repositories.AdvertisementRepo;
using Marketplace.Model.Models;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.AdvertisementService
{
    public class AdvertisementService : IAdvertisementService
    {
        private readonly IAdvertisementRepository _repo;
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

        public AdvertisementService(IAdvertisementRepository repo)
        {
            _repo = repo;
        }

        public async Task<(bool Success, long AdvertisementId, string Message)> CreateAsync(
            string? companyType,
            long? companyId,
            string? note,
            bool showInNoticeBoard,
            bool showInBanner,
            List<IFormFile>? files,
            string adminEmail,
            long adminCompanyId,
            long adminUserId)
        {
            if (string.IsNullOrWhiteSpace(note) && (files == null || files.Count == 0))
                return (false, 0, "Note or at least one image is required.");

            var normalizedType = string.IsNullOrWhiteSpace(companyType) ? "ALL" : companyType.Trim();
            long? targetCompanyId = companyId.HasValue && companyId.Value > 0 ? companyId : null;

            long advId = await _repo.CreateAsync(
                normalizedType,
                targetCompanyId,
                note?.Trim(),
                showInNoticeBoard,
                showInBanner,
                adminEmail);

            await SaveFilesAsync(advId, targetCompanyId, files, adminCompanyId, adminUserId);
            return (true, advId, "Advertisement published successfully.");
        }

        public Task<List<AdvertisementDto>> GetAllAsync()
        {
            return _repo.GetAllActiveAsync();
        }

        public async Task<(bool Found, string Message)> UpdateAsync(
            long id,
            string? companyType,
            long? companyId,
            string? note,
            bool showInNoticeBoard,
            bool showInBanner,
            List<string>? removeImages,
            List<IFormFile>? files,
            long adminCompanyId,
            long adminUserId)
        {
            if (!await _repo.ExistsAsync(id))
                return (false, "Advertisement not found.");

            var normalizedType = string.IsNullOrWhiteSpace(companyType) ? "ALL" : companyType.Trim();
            long? targetCompanyId = companyId.HasValue && companyId.Value > 0 ? companyId : null;

            await _repo.UpdateAsync(id, normalizedType, targetCompanyId, note?.Trim(), showInNoticeBoard, showInBanner);

            if (removeImages != null && removeImages.Count > 0)
                await _repo.DeleteImagesAsync((int)id, removeImages);

            await SaveFilesAsync(id, targetCompanyId, files, adminCompanyId, adminUserId);
            return (true, "Advertisement updated successfully.");
        }

        public async Task<(List<AdvertisementDto> NoticeBoard, List<AdvertisementDto> BannerAds, List<AdvertisementDto> DashboardAds)> GetFeedAsync(
            bool isAdmin,
            long companyId,
            string companyType)
        {
            var all = await _repo.GetFeedAsync(isAdmin, companyId, companyType);
            var noticeBoard = all.Where(a => a.ShowInNoticeBoard).ToList();
            var bannerAds = all.Where(a => a.ShowInBanner).ToList();
            var dashboardAds = all.Where(a => !a.ShowInNoticeBoard && !a.ShowInBanner).Take(5).ToList();
            return (noticeBoard, bannerAds, dashboardAds);
        }

        public Task<bool> DeleteAsync(long id)
        {
            return _repo.SoftDeleteAsync(id);
        }

        private async Task SaveFilesAsync(long advId, long? companyId, List<IFormFile>? files, long adminCompanyId, long adminUserId)
        {
            if (files == null || files.Count == 0) return;

            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
            if (!Directory.Exists(uploadPath))
                Directory.CreateDirectory(uploadPath);

            long uploadCompanyId = companyId ?? (adminCompanyId > 0 ? adminCompanyId : 1);
            long? userId = adminUserId > 0 ? adminUserId : null;

            foreach (var file in files)
            {
                if (file == null || file.Length <= 0) continue;
                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                if (Array.IndexOf(AllowedExtensions, ext) == -1) continue;

                var fileName = $"adv_{advId}_{Guid.NewGuid()}{ext}";
                using (var fs = new FileStream(Path.Combine(uploadPath, fileName), FileMode.Create))
                {
                    await file.CopyToAsync(fs);
                }

                await _repo.AddImageAsync(uploadCompanyId, userId, fileName, (int)advId);
            }
        }
    }
}
