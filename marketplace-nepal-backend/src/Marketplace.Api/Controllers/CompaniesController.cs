using Marketpalce.Repository.Repositories.ComponyRepo;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketpalce.Repository.Repositories.UserReop;
using Marketplace.Api.Models;
using Marketplace.Api.Services.Company;
using Marketplace.Api.Services.EmailService;
using Marketplace.Api.Services.Helper;
using Marketplace.Helpers;
using Marketplace.Model.Models;
using Marketplace.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Win32;
using System.Data;
using System.Net.Mail;
using Marketplace.Api.Filters;

namespace Marketplace.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CompaniesController : ControllerBase
    {
        private readonly ICompanyRepository _companies;
        private readonly ICompanyTypeService _companyTypeService;
        private readonly IEmailService _emailService;
        private readonly IUserRepository _users;
        private readonly IStaticValueRepository _staticValueRepo;

        public CompaniesController(ICompanyRepository companies, ICompanyTypeService companyTypeService,
            IEmailService emailService, IUserRepository users, IStaticValueRepository staticValueRepo)
        {
            _emailService = emailService;
            _companies = companies;
            _companyTypeService = companyTypeService;
            _users = users;
            _staticValueRepo = staticValueRepo;
        }
        [HttpGet("send-registration-link")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Retailer", Roles = "admin")]
        public async Task<IActionResult> SendRegistrationLink( string email, string role, string company_id = null, string company_Name = null)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return BadRequest(new { message = "Email is required." });
            }

            var existingUser = await _users.GetByEmailAsync(email.Trim().ToLowerInvariant());
            if (existingUser != null)
            {
                return BadRequest(new { message = "User already exists with this email." });
            }

            string? customClaim = company_id!=null ? company_id: HttpContext.User.GetClaimValue("company_id");
            string? ComponeyNamer = company_Name != null ? company_Name: HttpContext.User.GetClaimValue("company_Name");

            await _companyTypeService.SendRegistrationEmailAsync(
                email,
                customClaim,
                ComponeyNamer,
                role
            );
            return Ok(new
            {
                message = "Registration link sent to email"
            });
        }



        /// <summary>
        /// Get company by id. Any authenticated user can view their own company; ADMIN can view any.
        /// </summary>
        [HttpGet("{id:long}")]
        public async Task<IActionResult> GetById(long id)
        {
            var claimCompanyId = HttpContext.User.GetClaimValue("company_id");
            var claimCompanyType = HttpContext.User.GetClaimValue("company_type");
            if (!string.Equals(claimCompanyType, "ADMIN", StringComparison.OrdinalIgnoreCase)
                && (!long.TryParse(claimCompanyId, out var cid) || cid != id))
            {
                return Forbid();
            }

            var c = await _companies.GetByIdAsync(id);
            if (c == null) return NotFound();
            return Ok(c);
        }

        /// <summary>
        /// List companies (paged). Any authenticated user can view.
        /// </summary>
        [HttpGet]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        {
            var items = await _companies.ListAsync(page, pageSize);
            return Ok(items);
        }
        [HttpPost("approve")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> ApproveCompany([FromBody] ApproveCompanyRequest req)
        {
            if (req == null || req.CompanyId <= 0)
                return BadRequest(new { error = "Valid company ID is required." });

            try
            {
                var fgUpperCheck = (req.ApproveFg ?? string.Empty).ToUpperInvariant();
                if (fgUpperCheck == "S" || fgUpperCheck == "N")
                {
                    var targetCompany = await _companies.GetByIdAsync(req.CompanyId);
                    if (targetCompany != null && string.Equals(targetCompany.CompanyType, "ADMIN", StringComparison.OrdinalIgnoreCase))
                    {
                        return BadRequest(new { success = false, message = "Super Admin company cannot be suspended or rejected." });
                    }
                }

                // 1️⃣ Update company + users and get admin emails
                var (totalRows, emails) = await _companies.ApproveCompanyAsync(
                    req.CompanyId,
                    req.ApproveFg,
                    req.RejectComment ?? string.Empty,
                    req.SuspendTs);

                // 2️⃣ Assign categories if provided
                if (!string.IsNullOrWhiteSpace(req.AssignCategory))
                {
                    var categoryIds = req.AssignCategory
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => long.Parse(x.Trim()));

                    foreach (var categoryId in categoryIds)
                    {
                        await _companies.AssignCategoryAsync(categoryId, req.CompanyId);
                    }
                }

                // 3️⃣ Send email to Cadmin users if approved
                if (req.ApproveFg.ToUpper() == "Y" && emails.Any())
                {
                    var placeholders = new Dictionary<string, string>();
                    var html = await MailHelper.GetTemplateAsync(_staticValueRepo, "CompanyApprovedTemplate", placeholders, "Company Approved");
                    if (string.IsNullOrWhiteSpace(html))
                    {
                        var bodyHtml = @"
                        <h3 style=""margin-top:0;color:#0f172a;"">Congratulations!</h3>
                        <p>Your company has been <strong>approved</strong> on Nepal Distributors.</p>
                        <p>You can now sign in and start placing orders, managing products, and connecting with partners.</p>";
                        html = MailHelper.WrapEmail("Company Approved", bodyHtml);
                    }

                    foreach (var email in emails)
                    {
                        try
                        {
                            await _emailService.SendAsync(
                                email,
                                "Company Approved - Nepal Distributors",
                                html
                            );
                        }
                        catch (Exception mailEx)
                        {
                            Console.WriteLine($"Company approval email failed for {email}: {mailEx.Message}");
                        }
                    }
                }

                var fgUpper = (req.ApproveFg ?? string.Empty).ToUpperInvariant();
                return Ok(new
                {
                    success = true,
                    message = fgUpper == "Y"
                        ? "Company approved successfully."
                        : fgUpper == "S"
                            ? "Company suspended."
                            : "Company rejected.",
                    totalRows
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("{id:long}/categories")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> GetAssignedCategories(long id)
        {
            var ids = await _companies.GetAssignedCategoryIdsAsync(id);
            return Ok(ids);
        }

        public class AssignCategoriesPayload
        {
            public List<long> CategoryIds { get; set; } = new();
        }

        [HttpPost("{id:long}/categories")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> SaveAssignedCategories(long id, [FromBody] AssignCategoriesPayload payload)
        {
            await _companies.ClearCompanyCategoriesAsync(id);
            if (payload?.CategoryIds != null)
            {
                foreach (var catId in payload.CategoryIds.Distinct())
                {
                    await _companies.AssignCategoryAsync(catId, id);
                }
            }
            return Ok(new { success = true, message = "Categories updated successfully." });
        }

        [HttpGet("{id}/detail")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin")]
        public async Task<IActionResult> GetCompanyDetail(int id)
        {
            var result = await _companies.GetCompanyDetailAsync(id);
            if (result == null)
                return NotFound();

            return Ok(result);
        }
        [HttpPost("update")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(20_000_000)]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer,ADMIN", Roles = "admin")]
        public async Task<IActionResult> UpdateCompany([FromForm] ComponieUpdateCommonModel model)
        {
            if (model?.Company == null)
                return BadRequest(new { error = "Company data is required." });

            try
            {
                var isAdmin = string.Equals(User.FindFirst("company_type")?.Value, "ADMIN", StringComparison.OrdinalIgnoreCase)
                    || User.Claims.Any(c => c.Type == System.Security.Claims.ClaimTypes.Role &&
                        (c.Value.Equals("sadmin", StringComparison.OrdinalIgnoreCase) ||
                         c.Value.EndsWith("_ADMIN", StringComparison.OrdinalIgnoreCase)));
                long.TryParse(model.Company.CompanyId, out var targetCompanyId);
                var existingCompany = targetCompanyId > 0 ? await _companies.GetByIdAsync(targetCompanyId) : null;
                var isKycRequired = string.Equals(existingCompany?.ApproveFg, "K", StringComparison.OrdinalIgnoreCase);
                var canEditAllFields = isAdmin || isKycRequired;

                // 📎 Handle document upload (only for Admin or KYC Required state)
                if (canEditAllFields && model.CompanyDocument != null && model.CompanyDocument.Length > 0)
                {
                    const long MaxFileBytes = 10 * 1024 * 1024;
                    if (model.CompanyDocument.Length > MaxFileBytes)
                        return BadRequest(new { error = "File too large." });

                    var allowedExtensions = new[] { ".pdf", ".jpg", ".jpeg", ".png", ".xlsx" };
                    var ext = Path.GetExtension(model.CompanyDocument.FileName).ToLowerInvariant();

                    if (!allowedExtensions.Contains(ext))
                        return BadRequest(new { error = "Invalid file type." });

                    var uniqueFileName = $"{Guid.NewGuid()}{ext}";
                    var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "ComponeyDetails");

                    if (!Directory.Exists(uploadPath))
                        Directory.CreateDirectory(uploadPath);

                    var filePath = Path.Combine(uploadPath, uniqueFileName);
                    using var fs = new FileStream(filePath, FileMode.Create);
                    await model.CompanyDocument.CopyToAsync(fs);

                    model.Company.RegistrationDocument = uniqueFileName;
                }
                GeoPoints? geo = null;
                if (!string.IsNullOrEmpty(model.Company.GoogleMapLocation))
                {
                    geo = GeoHelper.ParseGeoPoint(model.Company.GoogleMapLocation);
                }

                var company = canEditAllFields
                    ? new Company
                    {
                        Componeyid = model.Company.CompanyId,
                        Name = model.Company.Name?.Trim(),
                        ContactPerson = model.Company.CompamyPerson,
                        RegistrationDocument = model.Company.RegistrationDocument,
                        CompanyType = model.Company.CompanyType,
                        MobilePhone = model.Company.MobilePhone,
                        LandlinePhone = model.Company.LandLinePhone,
                        Location = model.Company.Address,
                        GoogleMapLocationpoint = geo,
                        Status = "updated"
                    }
                    : new Company
                    {
                        Componeyid = model.Company.CompanyId,
                        Location = model.Company.Address,
                        GoogleMapLocationpoint = geo
                    };

                var updated = await _companies.UpdateCompanyAsync(company);
                if (updated <= 0)
                    return NotFound(new { error = "Company not found." });

                if (canEditAllFields && model.Company.AssignCategory != null)
                {
                    long companyId = long.Parse(model.Company.CompanyId);
                    await _companies.ClearCompanyCategoriesAsync(companyId);

                    if (!string.IsNullOrWhiteSpace(model.Company.AssignCategory))
                    {
                        var categoryIds = model.Company.AssignCategory
                            .Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(x => long.Parse(x.Trim()));

                        foreach (var categoryId in categoryIds)
                        {
                            await _companies.AssignCategoryAsync(categoryId, companyId);
                        }
                    }
                }

                return Ok(new
                {
                    success = true,
                    message = "Company information saved successfully.",
                    updated
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "Company save failed.",
                    details = ex.Message
                });
            }
        }
        [HttpGet("{id}/notifications")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin")]
        public async Task<IActionResult> GetSettings(long id)
        {
            var result = await _companies.GetNotificationSettingsAsync(id);
            if (result == null) return NotFound();
            return Ok(new { success = true, data = result });
        }
        [HttpPost("notifications/update")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin")]
        public async Task<IActionResult> UpdateSettings([FromBody] UpdateNotificationSettingsRequest request)
        {
            await _companies.UpdateNotificationSettingsAsync(request);
            return Ok(new { success = true, message = "Settings updated!" });
        }

        public class SaveOrderAccessPayload
        {
            public string OrderFlowMode { get; set; } = "H";
            public List<string> AccessTypes { get; set; } = new();
        }

        public class AddCreditPayload
        {
            public int Amount { get; set; }
        }

        [HttpGet("{id:long}/order-access")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> GetOrderAccess(long id)
        {
            var (mode, types) = await _companies.GetOrderAccessAsync(id);
            return Ok(new { success = true, orderFlowMode = mode, accessTypes = types });
        }

        [HttpPost("{id:long}/order-access")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> SaveOrderAccess(long id, [FromBody] SaveOrderAccessPayload payload)
        {
            if (payload == null) return BadRequest(new { success = false, message = "Invalid payload." });
            await _companies.SaveOrderAccessAsync(id, payload.OrderFlowMode, payload.AccessTypes ?? new List<string>());
            return Ok(new { success = true, message = "Order access configuration saved." });
        }

        [HttpPost("{id:long}/add-credit")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> AddCredit(long id, [FromBody] AddCreditPayload payload)
        {
            if (payload == null || payload.Amount == 0)
                return BadRequest(new { success = false, message = "Credit amount must be non-zero." });
            var adminEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "admin";
            var newCredits = await _companies.AddCompanyCreditsAsync(id, payload.Amount, createdBy: adminEmail);
            return Ok(new { success = true, credits = newCredits, message = "Credits updated successfully." });
        }

        [HttpGet("{id:long}/credit-history")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer,ADMIN", Roles = "admin,editor")]
        public async Task<IActionResult> GetCreditHistory(long id, [FromQuery] int? limit = null)
        {
            var isAdmin = string.Equals(User.FindFirst("company_type")?.Value, "ADMIN", StringComparison.OrdinalIgnoreCase)
                || User.Claims.Any(c => c.Type == System.Security.Claims.ClaimTypes.Role &&
                    (c.Value.Equals("sadmin", StringComparison.OrdinalIgnoreCase) ||
                     c.Value.EndsWith("_ADMIN", StringComparison.OrdinalIgnoreCase)));
            var userCompanyId = User.FindFirst("company_id")?.Value;
            if (!isAdmin && userCompanyId != id.ToString())
                return Forbid();

            var history = await _companies.GetCreditHistoryAsync(id, limit);
            return Ok(new { success = true, data = history });
        }
    }

}
