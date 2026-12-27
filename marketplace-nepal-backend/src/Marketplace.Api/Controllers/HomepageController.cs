using Marketplace.Api.Services.HomepageService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace Marketplace.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [AllowAnonymous]
    public class HomepageController : ControllerBase
    {
        private readonly IHomepageService _service;

        public HomepageController(IHomepageService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
        }

        [HttpGet]
        public async Task<IActionResult> GetHomepageData()
        {
            try
            {
                var response = await _service.GetHomepageDataAsync();
                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = "An error occurred fetching homepage data.", details = ex.Message });
            }
        }
    }
}
