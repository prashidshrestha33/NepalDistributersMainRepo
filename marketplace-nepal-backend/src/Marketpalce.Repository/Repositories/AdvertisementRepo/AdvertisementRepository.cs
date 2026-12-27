using Dapper;
using Marketplace.Model.Models;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.AdvertisementRepo
{
    public class AdvertisementRepository : IAdvertisementRepository
    {
        private readonly IDbConnection _db;

        public AdvertisementRepository(IDbConnection db)
        {
            _db = db;
        }

        public Task<long> CreateAsync(string companyType, long? companyId, string? note, bool showInNoticeBoard, bool showInBanner, string createdBy)
        {
            return _db.QuerySingleAsync<long>(@"
                INSERT INTO dbo.advertisment (company_type, company_id, note, show_in_notice_board, add_in_banner, is_active, created_at, created_by)
                OUTPUT INSERTED.advertisement_id
                VALUES (@CompanyType, @CompanyId, @Note, @ShowInNoticeBoard, @ShowInBanner, 1, SYSUTCDATETIME(), @CreatedBy);",
                new
                {
                    CompanyType = companyType,
                    CompanyId = companyId,
                    Note = note,
                    ShowInNoticeBoard = showInNoticeBoard,
                    ShowInBanner = showInBanner,
                    CreatedBy = createdBy
                });
        }

        public Task AddImageAsync(long companyId, long? userId, string imageFileName, int advertisementId)
        {
            return _db.ExecuteAsync(@"
                INSERT INTO dbo.Global_Uploades (company_id, request_id, user_id, image, advertisement_id)
                VALUES (@CompanyId, NULL, @UserId, @Image, @AdvertisementId);",
                new
                {
                    CompanyId = companyId,
                    UserId = userId,
                    Image = imageFileName,
                    AdvertisementId = advertisementId
                });
        }

        public async Task<List<AdvertisementDto>> GetAllActiveAsync()
        {
            var allActive = (await _db.QueryAsync<AdvertisementDto>(@"
                SELECT
                    a.advertisement_id AS AdvertisementId,
                    a.company_type AS CompanyType,
                    a.company_id AS CompanyId,
                    c.name AS CompanyName,
                    a.note AS Note,
                    a.show_in_notice_board AS ShowInNoticeBoard,
                    CAST(CASE WHEN ISNULL(a.add_in_banner, 0) = 1 THEN 1 ELSE 0 END AS BIT) AS ShowInBanner,
                    a.created_at AS CreatedAt,
                    a.created_by AS CreatedBy
                FROM dbo.advertisment a
                LEFT JOIN dbo.companies c ON c.id = a.company_id
                WHERE ISNULL(a.is_active, 1) = 1
                ORDER BY a.created_at DESC, a.advertisement_id DESC;")).ToList();

            return await AttachImagesAsync(allActive);
        }

        public async Task<bool> ExistsAsync(long id)
        {
            var existing = await _db.QueryFirstOrDefaultAsync<long?>(
                "SELECT advertisement_id FROM dbo.advertisment WHERE advertisement_id = @Id AND ISNULL(is_active, 1) = 1",
                new { Id = id });
            return existing.HasValue;
        }

        public Task UpdateAsync(long id, string companyType, long? companyId, string? note, bool showInNoticeBoard, bool showInBanner)
        {
            return _db.ExecuteAsync(@"
                UPDATE dbo.advertisment
                SET company_type = @CompanyType,
                    company_id = @CompanyId,
                    note = @Note,
                    show_in_notice_board = @ShowInNoticeBoard,
                    add_in_banner = @ShowInBanner
                WHERE advertisement_id = @Id;",
                new
                {
                    Id = id,
                    CompanyType = companyType,
                    CompanyId = companyId,
                    Note = note,
                    ShowInNoticeBoard = showInNoticeBoard,
                    ShowInBanner = showInBanner
                });
        }

        public Task DeleteImagesAsync(int advertisementId, IEnumerable<string> imageFileNames)
        {
            var list = imageFileNames.ToList();
            if (list.Count == 0) return Task.CompletedTask;
            return _db.ExecuteAsync(
                "DELETE FROM dbo.Global_Uploades WHERE advertisement_id = @AdvertisementId AND image IN @Images;",
                new { AdvertisementId = advertisementId, Images = list });
        }

        public async Task<List<AdvertisementDto>> GetFeedAsync(bool isAdmin, long companyId, string companyType)
        {
            var allActive = (await _db.QueryAsync<AdvertisementDto>(@"
                SELECT
                    a.advertisement_id AS AdvertisementId,
                    a.company_type AS CompanyType,
                    a.company_id AS CompanyId,
                    c.name AS CompanyName,
                    a.note AS Note,
                    a.show_in_notice_board AS ShowInNoticeBoard,
                    CAST(CASE WHEN ISNULL(a.add_in_banner, 0) = 1 THEN 1 ELSE 0 END AS BIT) AS ShowInBanner,
                    a.created_at AS CreatedAt,
                    a.created_by AS CreatedBy
                FROM dbo.advertisment a
                LEFT JOIN dbo.companies c ON c.id = a.company_id
                WHERE ISNULL(a.is_active, 1) = 1
                  AND (
                      @IsAdmin = 1
                      OR (a.company_id IS NOT NULL AND a.company_id = @CompanyId)
                      OR (a.company_id IS NULL AND (
                          UPPER(ISNULL(a.company_type, 'ALL')) = 'ALL'
                          OR LOWER(LTRIM(RTRIM(ISNULL(a.company_type, '')))) = LOWER(LTRIM(RTRIM(@CompanyType)))
                      ))
                  )
                ORDER BY a.created_at DESC, a.advertisement_id DESC;",
                new { IsAdmin = isAdmin ? 1 : 0, CompanyId = companyId, CompanyType = companyType })).ToList();

            return await AttachImagesAsync(allActive);
        }

        public async Task<bool> SoftDeleteAsync(long id)
        {
            var rows = await _db.ExecuteAsync(
                "UPDATE dbo.advertisment SET is_active = 0 WHERE advertisement_id = @Id;",
                new { Id = id });
            return rows > 0;
        }

        private async Task<List<AdvertisementDto>> AttachImagesAsync(List<AdvertisementDto> list)
        {
            if (list.Count == 0) return list;

            var ids = list.Select(a => (int)a.AdvertisementId).ToList();
            var imgs = (await _db.QueryAsync<(int AdvertisementId, string Image)>(@"
                SELECT advertisement_id AS AdvertisementId, image AS Image
                FROM dbo.Global_Uploades
                WHERE advertisement_id IN @Ids
                ORDER BY id ASC;", new { Ids = ids })).ToList();

            foreach (var ad in list)
            {
                ad.Images = imgs
                    .Where(i => i.AdvertisementId == (int)ad.AdvertisementId)
                    .Select(i => i.Image)
                    .ToList();
            }
            return list;
        }
    }
}
