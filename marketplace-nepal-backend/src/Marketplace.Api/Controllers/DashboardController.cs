using Marketplace.Api.Services.DashboardService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Marketplace.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _service;

        public DashboardController(IDashboardService service)
        {
            _service = service;
        }

        public class TrackVisitDto
        {
            public string? PagePath { get; set; }
        }

        [HttpPost("track-visit")]
        [AllowAnonymous]
        public async Task<IActionResult> TrackVisit([FromBody] TrackVisitDto? body)
        {
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            long? userId = null;
            var uidClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("userId")?.Value;
            if (long.TryParse(uidClaim, out var parsedUid)) userId = parsedUid;

            await _service.TrackVisitAsync(body?.PagePath ?? "/", ip, userId);
            return Ok(new { success = true });
        }

        [HttpGet("summary")]
        [Authorize]
        public async Task<IActionResult> GetSummary()
        {
            var roles = User.Claims
                .Where(c => c.Type == ClaimTypes.Role)
                .Select(c => (c.Value ?? "").Trim().ToLowerInvariant())
                .ToList();

            var companyTypeClaim = User.Claims
                .FirstOrDefault(c => c.Type.Equals("company_type", StringComparison.OrdinalIgnoreCase)
                                  || c.Type.Equals("companyType", StringComparison.OrdinalIgnoreCase))?.Value ?? "";

            long companyId = 0;
            var cidClaim = User.Claims
                .FirstOrDefault(c => c.Type.Equals("company_id", StringComparison.OrdinalIgnoreCase)
                                  || c.Type.Equals("companyId", StringComparison.OrdinalIgnoreCase))?.Value;
            long.TryParse(cidClaim, out companyId);

            bool isSuperAdmin = roles.Contains("sadmin") || companyTypeClaim.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);
            var summary = await _service.GetSummaryAsync(isSuperAdmin, companyId);
            return Ok(summary);
        }
    }
}
