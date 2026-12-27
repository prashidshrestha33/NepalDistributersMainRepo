using Marketplace.Api.Services.ImportService;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Marketplace.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ImportController : ControllerBase
    {
        private readonly IImportService _service;

        public ImportController(IImportService service)
        {
            _service = service;
        }

        [HttpPost("products")]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(StatusCodes.Status202Accepted)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> ImportProducts([FromForm] ImportProductsRequest request)
        {
            var createdBy = User?.FindFirst("emailaddress")?.Value
                ?? User?.FindFirst(ClaimTypes.Email)?.Value
                ?? "system";
            var companyIdClaim = User?.FindFirst("company_id")?.Value;
            int? companyId = int.TryParse(companyIdClaim, out var cid) ? cid : null;

            var (success, jobId, error) = await _service.StartProductImportAsync(request.File, createdBy, companyId);
            if (!success)
                return BadRequest(new { error });

            var statusUrl = Url.Action(nameof(GetJobStatus), new { id = jobId });
            return Accepted(statusUrl!, new { jobId, statusUrl });
        }

        [HttpGet("status/{id:guid}")]
        public IActionResult GetJobStatus([FromRoute] Guid id)
        {
            var status = _service.GetJobStatus(id);
            if (status == null) return NotFound(new { error = "Job not found" });
            return Ok(status);
        }

        public class ImportProductsRequest
        {
            [FromForm]
            public IFormFile? File { get; set; }
        }
    }
}
