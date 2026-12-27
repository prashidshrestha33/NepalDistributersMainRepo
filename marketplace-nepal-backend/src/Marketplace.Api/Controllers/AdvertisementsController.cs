using Dapper;
using Marketplace.Api.Filters;
using Marketplace.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Marketplace.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AdvertisementsController : ControllerBase
    {
        private readonly IDbConnection _db;

        public AdvertisementsController(IDbConnection db)
        {
            _db = db;
        }

        [HttpPost]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Create(
            [FromForm] string? companyType,
            [FromForm] long? companyId,
            [FromForm] string? note,
            [FromForm] bool showInNoticeBoard = false,
            [FromForm] bool showInBanner = false,
            List<IFormFile>? files = null)
        {

            if (string.IsNullOrWhiteSpace(note) && (files == null || files.Count == 0))
                return BadRequest(new { success = false, message = "Note or at least one image is required." });

            var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue("email") ?? "admin";
            long.TryParse(User.FindFirstValue("company_id"), out var adminCompanyId);
            long.TryParse(User.FindFirstValue("Userid"), out var adminUserId);

            var normalizedType = string.IsNullOrWhiteSpace(companyType) ? "ALL" : companyType.Trim();

            long advId = await _db.QuerySingleAsync<long>(@"
                INSERT INTO dbo.advertisment (company_type, company_id, note, show_in_notice_board, add_in_banner, is_active, created_at, created_by)
                OUTPUT INSERTED.advertisement_id
                VALUES (@CompanyType, @CompanyId, @Note, @ShowInNoticeBoard, @ShowInBanner, 1, SYSUTCDATETIME(), @CreatedBy);",
                new
                {
                    CompanyType = normalizedType,
                    CompanyId = companyId.HasValue && companyId.Value > 0 ? companyId : (long?)null,
                    Note = note?.Trim(),
                    ShowInNoticeBoard = showInNoticeBoard,
                    ShowInBanner = showInBanner,
                    CreatedBy = adminEmail
                });

            if (files != null && files.Count > 0)
            {
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
                if (!Directory.Exists(uploadPath))
                    Directory.CreateDirectory(uploadPath);

                var allowed = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
                long uploadCompanyId = (companyId.HasValue && companyId.Value > 0) ? companyId.Value : (adminCompanyId > 0 ? adminCompanyId : 1);

                foreach (var file in files)
                {
                    if (file == null || file.Length <= 0) continue;
                    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                    if (Array.IndexOf(allowed, ext) == -1) continue;

                    var fileName = $"adv_{advId}_{Guid.NewGuid()}{ext}";
                    using (var fs = new FileStream(Path.Combine(uploadPath, fileName), FileMode.Create))
                    {
                        await file.CopyToAsync(fs);
                    }

                    await _db.ExecuteAsync(@"
                        INSERT INTO dbo.Global_Uploades (company_id, request_id, user_id, image, advertisement_id)
                        VALUES (@CompanyId, NULL, @UserId, @Image, @AdvertisementId);",
                        new
                        {
                            CompanyId = uploadCompanyId,
                            UserId = adminUserId > 0 ? adminUserId : (long?)null,
                            Image = fileName,
                            AdvertisementId = (int)advId
                        });
                }
            }

            return Ok(new { success = true, advertisementId = advId, message = "Advertisement published successfully." });
        }

        public class AdvertisementDto
        {
            public long AdvertisementId { get; set; }
            public string? CompanyType { get; set; }
            public long? CompanyId { get; set; }
            public string? CompanyName { get; set; }
            public string? Note { get; set; }
            public bool ShowInNoticeBoard { get; set; }
            public bool ShowInBanner { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
            public string? CreatedBy { get; set; }
            public List<string> Images { get; set; } = new();
        }

        private async Task<List<AdvertisementDto>> AttachImagesAsync(IEnumerable<AdvertisementDto> ads)
        {
            var list = ads.ToList();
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

        [HttpGet]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> GetAll()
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

            var ads = await AttachImagesAsync(allActive);
            return Ok(new { success = true, data = ads });
        }

        [HttpPut("{id:long}")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Update(
            long id,
            [FromForm] string? companyType,
            [FromForm] long? companyId,
            [FromForm] string? note,
            [FromForm] bool showInNoticeBoard = false,
            [FromForm] bool showInBanner = false,
            [FromForm] List<string>? removeImages = null,
            List<IFormFile>? files = null)
        {
            var existing = await _db.QueryFirstOrDefaultAsync<long?>(
                "SELECT advertisement_id FROM dbo.advertisment WHERE advertisement_id = @Id AND ISNULL(is_active, 1) = 1",
                new { Id = id });
            if (!existing.HasValue)
                return NotFound(new { success = false, message = "Advertisement not found." });

            var normalizedType = string.IsNullOrWhiteSpace(companyType) ? "ALL" : companyType.Trim();
            await _db.ExecuteAsync(@"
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
                    CompanyType = normalizedType,
                    CompanyId = companyId.HasValue && companyId.Value > 0 ? companyId : (long?)null,
                    Note = note?.Trim(),
                    ShowInNoticeBoard = showInNoticeBoard,
                    ShowInBanner = showInBanner
                });

            if (removeImages != null && removeImages.Count > 0)
            {
                await _db.ExecuteAsync(
                    "DELETE FROM dbo.Global_Uploades WHERE advertisement_id = @AdvertisementId AND image IN @Images;",
                    new { AdvertisementId = (int)id, Images = removeImages });
            }

            if (files != null && files.Count > 0)
            {
                long.TryParse(User.FindFirstValue("company_id"), out var adminCompanyId);
                long.TryParse(User.FindFirstValue("Userid"), out var adminUserId);
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
                if (!Directory.Exists(uploadPath))
                    Directory.CreateDirectory(uploadPath);

                var allowed = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
                long uploadCompanyId = (companyId.HasValue && companyId.Value > 0) ? companyId.Value : (adminCompanyId > 0 ? adminCompanyId : 1);

                foreach (var file in files)
                {
                    if (file == null || file.Length <= 0) continue;
                    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                    if (Array.IndexOf(allowed, ext) == -1) continue;

                    var fileName = $"adv_{id}_{Guid.NewGuid()}{ext}";
                    using (var fs = new FileStream(Path.Combine(uploadPath, fileName), FileMode.Create))
                    {
                        await file.CopyToAsync(fs);
                    }

                    await _db.ExecuteAsync(@"
                        INSERT INTO dbo.Global_Uploades (company_id, request_id, user_id, image, advertisement_id)
                        VALUES (@CompanyId, NULL, @UserId, @Image, @AdvertisementId);",
                        new
                        {
                            CompanyId = uploadCompanyId,
                            UserId = adminUserId > 0 ? adminUserId : (long?)null,
                            Image = fileName,
                            AdvertisementId = (int)id
                        });
                }
            }

            return Ok(new { success = true, message = "Advertisement updated successfully." });
        }

        [HttpGet("feed")]
        public async Task<IActionResult> GetFeed()
        {

            long.TryParse(User.FindFirstValue("company_id"), out var companyId);
            var companyType = (User.FindFirstValue("company_type") ?? "").Trim();
            bool isAdmin = string.Equals(companyType, "ADMIN", StringComparison.OrdinalIgnoreCase);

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

            var noticeBoard = await AttachImagesAsync(allActive.Where(a => a.ShowInNoticeBoard));
            var bannerAds = await AttachImagesAsync(allActive.Where(a => a.ShowInBanner));
            var dashboardAds = await AttachImagesAsync(allActive.Where(a => !a.ShowInNoticeBoard && !a.ShowInBanner).Take(5));

            return Ok(new { success = true, noticeBoard, bannerAds, dashboardAds });
        }

        [HttpDelete("{id:long}")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> Delete(long id)
        {
            var rows = await _db.ExecuteAsync(
                "UPDATE dbo.advertisment SET is_active = 0 WHERE advertisement_id = @Id;",
                new { Id = id });
            return rows > 0 ? Ok(new { success = true }) : NotFound();
        }
    }
}
