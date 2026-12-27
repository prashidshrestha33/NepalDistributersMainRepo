using Marketplace.Api.Filters;
using Marketplace.Api.Services.CreditRequestService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Marketplace.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CreditRequestsController : ControllerBase
    {
        private readonly ICreditRequestService _service;

        public CreditRequestsController(ICreditRequestService service)
        {
            _service = service;
        }

        [HttpGet("config")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCreditConfig()
        {
            var cfg = await _service.GetConfigAsync();
            return Ok(new
            {
                success = true,
                creditPrice = cfg.CreditPrice,
                sellerPerOrder = cfg.SellerPerOrder,
                buyerPerOrder = cfg.BuyerPerOrder,
                useMultiCredit = cfg.UseMultiCredit,
                qrImage = cfg.QrImage,
                remarksText = cfg.RemarksText
            });
        }

        [HttpPost("submit")]
        [AllowAnonymous]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> SubmitCreditRequest(
            [FromForm] long companyId,
            [FromForm] long? userId,
            [FromForm] int quantity,
            [FromForm] string? remarks,
            IFormFile? file)
        {
            var (success, requestId, message) = await _service.SubmitAsync(companyId, userId, quantity, remarks, file);
            if (!success)
                return BadRequest(new { success = false, message });

            return Ok(new { success = true, requestId, message });
        }

        [HttpPost("{requestId:long}/reupload")]
        [AllowAnonymous]
        [RequestSizeLimit(10_000_000)]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> ReuploadReceipt(long requestId, [FromForm] long companyId, [FromForm] long? userId, IFormFile file)
        {
            var (success, statusCode, imageId, fileName, message) = await _service.ReuploadReceiptAsync(requestId, companyId, userId, file);
            if (!success)
                return StatusCode(statusCode, new { success = false, message });

            return Ok(new { success = true, imageId, fileName });
        }

        [HttpGet]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> GetAllCreditRequests()
        {
            var list = await _service.GetAllAsync();
            return Ok(new { success = true, data = list });
        }

        public class ApproveCreditPayload
        {
            public int? Quantity { get; set; }
        }

        [HttpPost("{requestId:long}/approve")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> ApproveCreditRequest(long requestId, [FromBody] ApproveCreditPayload? payload = null)
        {
            var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
            var (success, statusCode, message) = await _service.ApproveAsync(requestId, payload?.Quantity, adminEmail);
            if (!success)
                return StatusCode(statusCode, new { success = false, message });

            return Ok(new { success = true, message });
        }

        public class SendIssueMailPayload
        {
            public string Subject { get; set; } = "Credit Request Issue";
            public string Message { get; set; } = "";
            public string? ToEmail { get; set; }
        }

        [HttpPost("{requestId:long}/send-mail")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> SendIssueMail(long requestId, [FromBody] SendIssueMailPayload payload)
        {
            var (success, message) = await _service.SendIssueMailAsync(requestId, payload?.Subject, payload?.Message, payload?.ToEmail);
            if (!success)
                return BadRequest(new { success = false, message });

            return Ok(new { success = true, message });
        }
    }
}
