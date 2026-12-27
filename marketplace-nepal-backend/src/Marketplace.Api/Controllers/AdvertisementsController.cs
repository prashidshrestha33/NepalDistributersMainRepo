using Marketplace.Api.Filters;
using Marketplace.Api.Services.AdvertisementService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Marketplace.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AdvertisementsController : ControllerBase
    {
        private readonly IAdvertisementService _service;

        public AdvertisementsController(IAdvertisementService service)
        {
            _service = service;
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
            var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue("email") ?? "admin";
            long.TryParse(User.FindFirstValue("company_id"), out var adminCompanyId);
            long.TryParse(User.FindFirstValue("Userid"), out var adminUserId);

            var (success, advertisementId, message) = await _service.CreateAsync(
                companyType, companyId, note, showInNoticeBoard, showInBanner, files,
                adminEmail, adminCompanyId, adminUserId);

            if (!success)
                return BadRequest(new { success = false, message });

            return Ok(new { success = true, advertisementId, message });
        }

        [HttpGet]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> GetAll()
        {
            var ads = await _service.GetAllAsync();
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
            long.TryParse(User.FindFirstValue("company_id"), out var adminCompanyId);
            long.TryParse(User.FindFirstValue("Userid"), out var adminUserId);

            var (found, message) = await _service.UpdateAsync(
                id, companyType, companyId, note, showInNoticeBoard, showInBanner, removeImages, files,
                adminCompanyId, adminUserId);

            if (!found)
                return NotFound(new { success = false, message });

            return Ok(new { success = true, message });
        }

        [HttpGet("feed")]
        public async Task<IActionResult> GetFeed()
        {
            long.TryParse(User.FindFirstValue("company_id"), out var companyId);
            var companyType = (User.FindFirstValue("company_type") ?? "").Trim();
            bool isAdmin = string.Equals(companyType, "ADMIN", StringComparison.OrdinalIgnoreCase);

            var (noticeBoard, bannerAds, dashboardAds) = await _service.GetFeedAsync(isAdmin, companyId, companyType);
            return Ok(new { success = true, noticeBoard, bannerAds, dashboardAds });
        }

        [HttpDelete("{id:long}")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> Delete(long id)
        {
            var deleted = await _service.DeleteAsync(id);
            return deleted ? Ok(new { success = true }) : NotFound();
        }
    }
}
