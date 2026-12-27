using Marketpalce.Repository.Repositories.ProductRepo;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketplace.Api.Models;
using Marketplace.Api.Services.EmailService;
using Marketplace.Api.Services.Helper;
using Marketplace.Model.Models;
using Marketplace.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Marketplace.Api.Filters;
using Marketplace.Api.Services.Order;
using Marketplace.Api.Services.FcmNotificationService;
using Marketpalce.Repository.Repositories.OrderRepo;

namespace Marketplace.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ProductController : ControllerBase
    {
        private readonly IProductRepository repositorysitory;
        private readonly IDbConnection _db;
        private readonly IOrderService _orderService;
        private readonly IFcmNotificationService _fcmService;
        private readonly IOrderRepository _orderRepo;
        private readonly IEmailService _emailService;
        private readonly IStaticValueRepository _staticValueRepo;
        private ModuleToCommon moduleToCommon = new ModuleToCommon();
        public ProductController(
            IProductRepository repo,
            IDbConnection db,
            IOrderService orderService,
            IFcmNotificationService fcmService,
            IOrderRepository orderRepo,
            IEmailService emailService,
            IStaticValueRepository staticValueRepo)
        {
            repositorysitory = repo;
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _orderService = orderService ?? throw new ArgumentNullException(nameof(orderService));
            _fcmService = fcmService ?? throw new ArgumentNullException(nameof(fcmService));
            _orderRepo = orderRepo ?? throw new ArgumentNullException(nameof(orderRepo));
            _emailService = emailService ?? throw new ArgumentNullException(nameof(emailService));
            _staticValueRepo = staticValueRepo ?? throw new ArgumentNullException(nameof(staticValueRepo));
        }
        [HttpPost("Review")]
        public async Task<IActionResult> AddReview([FromBody] ProductReview review)
        {
            var result = await repositorysitory.AddReviewAsync(review);

            if (result > 0)
            {
                return Ok(new { message = "Review saved successfully" });
            }

            return BadRequest("Failed to save review");
        }

        [HttpGet]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> Get(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] int? categoryId = null,
            [FromQuery] long? companyId = null,
            [FromQuery] long? brandId = null,
            [FromQuery] long? manufacturerId = null,
            [FromQuery] string? keyword = null,
            [FromQuery] bool? activeFlag = null,
            [FromQuery] bool myProducts = false)
        {
            string? userEmail = null;
            if (myProducts)
            {
                userEmail = User.FindFirstValue(ClaimTypes.Email) 
                           ?? User.FindFirstValue("email") 
                           ?? User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");
            }

            var result = await repositorysitory.GetPaginatedAsync(page, pageSize, categoryId, companyId, brandId, manufacturerId, keyword, activeFlag, userEmail, GetNonAdminCompanyId());
            return Ok(ApiResponse<Marketplace.Model.Models.PagedResult<ProductModel>>.Ok(result));
        }

        [HttpGet("stats")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetDashboardStats([FromQuery] bool myProducts = false, [FromQuery] long? companyId = null)
        {
            try
            {
                // Resolve User Email if myProducts is true
                string? userEmail = null;
                if (myProducts)
                {
                    userEmail = User.FindFirstValue(ClaimTypes.Email) 
                               ?? User.FindFirstValue("email") 
                               ?? User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");
                }

                var param = new DynamicParameters();
                param.Add("CompanyId", companyId);
                param.Add("UserEmail", userEmail);

                // Filter logic: 
                // If myProducts is true, filter by created_by = @UserEmail
                // Else if companyId is provided, filter by company_id = @CompanyId
                string filter = " WHERE 1=1";
                if (myProducts && !string.IsNullOrEmpty(userEmail))
                {
                    filter = " WHERE prod.created_by = @UserEmail";
                }
                else if (companyId.HasValue)
                {
                    filter = " WHERE prod.company_id = @CompanyId";
                }

                // Card 1: Total Count
                var totalSql = $"SELECT COUNT(*) FROM products prod {filter}";
                int totalCount = await _db.ExecuteScalarAsync<int>(totalSql, param);
                
                // Card 2: Approved
                var approvedSql = $@"SELECT COUNT(*) FROM products prod {filter} 
                                   AND (UPPER(prod.status) = 'APPROVED' OR prod.approve_fg = '1')";
                int approvedCount = await _db.ExecuteScalarAsync<int>(approvedSql, param);

                // Card 3: Pending
                var pendingSql = $@"SELECT COUNT(*) FROM products prod {filter} 
                                  AND UPPER(ISNULL(prod.status, '')) <> 'REJECTED'
                                  AND (UPPER(prod.status) = 'PENDING' OR prod.status IS NULL OR prod.approve_fg = '0')";
                int waitingCount = await _db.ExecuteScalarAsync<int>(pendingSql, param);

                // Card 4: Rejected (within 7 days)
                var rejectedSql = $@"SELECT COUNT(*) FROM products prod {filter}
                                   AND UPPER(ISNULL(prod.status, '')) = 'REJECTED'
                                   AND COALESCE(prod.approve_ts, prod.updated_at, prod.created_at) >= DATEADD(day, -7, SYSUTCDATETIME())";
                int rejectedCount = await _db.ExecuteScalarAsync<int>(rejectedSql, param);

                // Sidebar Joins Filter
                string joinFilter = "";
                if (myProducts && !string.IsNullOrEmpty(userEmail))
                {
                    joinFilter = " AND prod.created_by = @UserEmail";
                }
                else if (companyId.HasValue)
                {
                    joinFilter = " AND prod.company_id = @CompanyId";
                }

                var topBrands = await _db.QueryAsync<dynamic>($@"
                    SELECT TOP 4 
                        COALESCE(sv.static_value, 'Brand ' + CAST(prod.brand_id AS VARCHAR)) AS name, 
                        prod.brand_id AS id, 
                        COUNT(*) AS productCount
                    FROM products prod
                    LEFT JOIN static_value sv ON prod.brand_id = sv.static_id
                    WHERE prod.brand_id > 0 {joinFilter}
                    GROUP BY sv.static_value, prod.brand_id
                    ORDER BY productCount DESC", param);

                var topManufacturers = await _db.QueryAsync<dynamic>($@"
                    SELECT TOP 4 
                        COALESCE(m.name, 'Manuf. ' + CAST(prod.manufacturer_id AS VARCHAR)) AS name, 
                        prod.manufacturer_id AS id, 
                        COUNT(*) AS productCount
                    FROM products prod
                    LEFT JOIN manufacturers m ON prod.manufacturer_id = m.id
                    WHERE prod.manufacturer_id > 0 {joinFilter}
                    GROUP BY m.name, prod.manufacturer_id
                    ORDER BY productCount DESC", param);

                return Ok(new {
                    globalCatalogCount = totalCount,
                    myProductsCount = approvedCount,
                    waitingApprovalCount = waitingCount,
                    rejectedCount = rejectedCount,
                    topBrands = topBrands,
                    topManufacturers = topManufacturers
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message, details = ex.StackTrace });
            }
        }

        private long? GetNonAdminCompanyId()
        {
            var isSuperAdmin = User.HasClaim(c =>
                c.Type == ClaimTypes.Role &&
                (c.Value.Equals("admin_ADMIN", StringComparison.OrdinalIgnoreCase) ||
                 c.Value.Equals("sadmin", StringComparison.OrdinalIgnoreCase) ||
                 c.Value.EndsWith("_ADMIN", StringComparison.OrdinalIgnoreCase)));

            if (isSuperAdmin) return null;

            var companyIdClaim = User.FindFirst("company_id")?.Value;
            return long.TryParse(companyIdClaim, out var cid) && cid > 0 ? cid : null;
        }

        [HttpGet("Categories")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<ActionResult<IEnumerable<CategoryDto>>> GetAllCategory()
            => Ok(await repositorysitory.GetAllCategoryAsync(GetNonAdminCompanyId()));

        [HttpGet("GetAllCategorybyparentid")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<ActionResult<IEnumerable<CategoryDto>>> GetAllCategorybyparentid([FromQuery] int parentId)
            => Ok(await repositorysitory.GetparentChild(parentId, GetNonAdminCompanyId()));
        
        [HttpPost("AddCatagory")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> CreateCatagory([FromForm] CreateCategoryDto dto)
        {

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return BadRequest(new { message = "Validation failed", errors });
            }
            
            try
            {
                string? imageUrl = null;

                if (dto.Image != null && dto.Image.Length > 0)
                {
                    var uploads = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");

                    if (!Directory.Exists(uploads))
                        Directory.CreateDirectory(uploads);

                    var fileName = $"{Guid.NewGuid()}_{dto.Image.FileName}";
                    var filePath = Path.Combine(uploads, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await dto.Image.CopyToAsync(stream);
                    }

                    imageUrl = fileName;
                }

                var id = await repositorysitory.AddCatagoryAsync(dto, imageUrl);

                return CreatedAtAction(nameof(GetCatagoryById), new { id }, new { id });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
        [HttpPost("Category/{id:int}")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> UpdateCategory(int id, [FromForm] CreateCategoryDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage);

                return BadRequest(new { message = "Validation failed", errors });
            }

            try
            {
                var existingCategory = await repositorysitory.GetCatagoryByIdAsync(id);

                if (existingCategory == null)
                    return NotFound(new { message = "Category not found" });

                string? imageUrl = existingCategory.Image;

                // If new image uploaded → replace
                if (dto.Image != null && dto.Image.Length > 0)
                {
                    var uploads = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");

                    if (!Directory.Exists(uploads))
                        Directory.CreateDirectory(uploads);

                    var fileName = $"{Guid.NewGuid()}_{dto.Image.FileName}";
                    var filePath = Path.Combine(uploads, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await dto.Image.CopyToAsync(stream);
                    }

                    imageUrl = fileName;
                }

                await repositorysitory.UpdateCategoryAsync(id, dto, imageUrl);

                return Ok(new { message = "Category updated successfully" });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpPost("move")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> MoveCatagory([FromBody] MoveCategoryDto dto)
        {
            try
            {
                await repositorysitory.MoveCatagoryAsync(dto);
                return NoContent();
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpGet("tree")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> CatagoryTree()
        {
            var nonAdminCompanyId = GetNonAdminCompanyId();
            if (nonAdminCompanyId.HasValue)
            {
                var cats = await repositorysitory.GetAllCategoryAsync(nonAdminCompanyId);
                return Ok(ApiResponse<List<CategoryDto>>.Ok(cats));
            }
            var json = await repositorysitory.GetCatagoryTreeJsonAsync();
            return Content(json, "application/json");
        }

        [HttpGet("children")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> CatagoryChildren([FromQuery] long? parentId)
        {
            var list = await repositorysitory.GetCatagoryChildrenAsync(parentId);
            return Ok(list);
        }

        [HttpGet("{id:long}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetCatagoryById(long id)
        {
            var item = await repositorysitory.GetCatagoryByIdAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        [HttpGet("Update/{id:int}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetProductById(int id)
        {
            var item = await repositorysitory.GetByIdAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        [HttpGet("GetCatagory/{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<ActionResult<ProductModel>> GetCatagory(int id)
        {
            var prod = await repositorysitory.GetByIdAsync(id);
            if (prod == null) return NotFound();
            return Ok(prod);
        }

        [HttpPost("AddProduct")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> AddProducts([FromForm] ProductModels dto)
        {
            var companyIdClaim = User.FindFirst("company_id");
            if (companyIdClaim == null)
                return Unauthorized();

            int companyId = int.Parse(companyIdClaim.Value);
            string? userEmail = User.FindFirstValue(ClaimTypes.Email)
                             ?? User.FindFirstValue("email")
                             ?? User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");

            var duplicateCount = await _db.ExecuteScalarAsync<int>(@"
                SELECT COUNT(1)
                FROM dbo.products
                WHERE LOWER(LTRIM(RTRIM(ISNULL(name, '')))) = LOWER(LTRIM(RTRIM(@Name)))
                  AND category_id = @CategoryId
                  AND brand_id = @BrandId
                  AND LOWER(ISNULL(status, '')) <> 'rejected';",
                new { Name = dto.Name ?? string.Empty, dto.CategoryId, dto.BrandId });
            if (duplicateCount > 0)
            {
                return Conflict(new
                {
                    success = false,
                    message = "A product with the same name, category, and brand already exists."
                });
            }

            // 🔹 Create product first
            ProductModel product = new ProductModel
            {
                Name = dto.Name,
                Description = dto.Description,
                Unit = dto.Unit,
                CategoryId = dto.CategoryId,
                BrandId = dto.BrandId,
                ManufacturerId = dto.ManufacturerId,
                Rate = dto.Rate,
                CompanyId = companyId,
                CreatedBy = userEmail,
                Status = "Pending",
                ActiveFlag = dto.ActiveFlag
            };

            product.Id = await repositorysitory.CreateAsync(product);

            // 🔹 Handle Multiple Images
            try
            {
                if (dto.ImageFiles != null && dto.ImageFiles.Count > 0)
                {
                    var uploads = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");

                    if (!Directory.Exists(uploads))
                        Directory.CreateDirectory(uploads);

                    var imageList = new List<ProductImageModel>();

                    for (int i = 0; i < dto.ImageFiles.Count; i++)
                    {
                        var file = dto.ImageFiles[i];

                        if (file.Length <= 0) continue;

                        var fileName = $"{Guid.NewGuid()}_{file.FileName}";
                        var filePath = Path.Combine(uploads, fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await file.CopyToAsync(stream);
                        }

                        imageList.Add(new ProductImageModel
                        {
                            ProductId = product.Id,
                            ImageName = fileName,
                            IsDefault = dto.DefaultImageIndex == i
                        });
                    }

                    await repositorysitory.InsertProductImagesAsync(product.Id, imageList);
                }
            }
            catch (Exception ex)
            {

                throw;
            }

            // Notify Admin users (Push + Email) when a product is added
            try
            {
                var admins = (await _db.QueryAsync<(long UserId, long? CompanyId, string? Email, string? FmcToken)>(@"
                    SELECT DISTINCT u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                    FROM dbo.users u
                    INNER JOIN dbo.companies c ON c.id = u.company_id
                    WHERE UPPER(ISNULL(c.company_type, '')) = 'ADMIN'")).ToList();

                var placeholders = new Dictionary<string, string>
                {
                    { "#ProductName#", product.Name ?? string.Empty },
                    { "#ProductId#", product.Id.ToString() },
                    { "#CreatedBy#", userEmail ?? string.Empty }
                };

                foreach (var admin in admins)
                {
                    if (!string.IsNullOrWhiteSpace(admin.FmcToken))
                    {
                        long notifId = 0;
                        try
                        {
                            notifId = await _orderRepo.InsertNotificationLogAsync(
                                admin.UserId, admin.CompanyId, "product_added", admin.FmcToken, "p");
                            await _fcmService.SendTemplateNotificationAsync(
                                admin.FmcToken,
                                "PushProductAddedTemplate",
                                "New Product Added",
                                $"Product \"{product.Name}\" has been added for approval.",
                                placeholders,
                                new Dictionary<string, string>
                                {
                                    { "type", "product_added" },
                                    { "productId", product.Id.ToString() },
                                    { "url", "/management/products" }
                                });
                            await _orderRepo.UpdateNotificationLogStatusAsync(notifId, "s");
                        }
                        catch
                        {
                            if (notifId > 0) try { await _orderRepo.UpdateNotificationLogStatusAsync(notifId, "e"); } catch { }
                        }
                    }
                    if (!string.IsNullOrWhiteSpace(admin.Email))
                    {
                        try
                        {
                            var html = await MailHelper.RenderEmailAsync(
                                _staticValueRepo,
                                "ProductAddedEmailTemplate",
                                "New Product Pending Approval",
                                @"<h3 style=""margin-top:0;color:#0f172a;"">New Product Submitted</h3>
                                  <p>Product <strong>#ProductName#</strong> was submitted by <strong>#CreatedBy#</strong> and is awaiting your approval.</p>",
                                placeholders);
                            await _emailService.SendAsync(admin.Email, $"New Product Added: {product.Name}", html);
                        }
                        catch { }
                    }
                }
            }
            catch { }

            return Ok(product);
        }

        [HttpPost("{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> UpdateProduct(int id, [FromForm] ProductModels dto)
        {
            var product = await repositorysitory.GetByIdAsync(id);
            if (product == null) return NotFound();

            var duplicateCount = await _db.ExecuteScalarAsync<int>(@"
                SELECT COUNT(1)
                FROM dbo.products
                WHERE id <> @Id
                  AND LOWER(LTRIM(RTRIM(ISNULL(name, '')))) = LOWER(LTRIM(RTRIM(@Name)))
                  AND category_id = @CategoryId
                  AND brand_id = @BrandId
                  AND LOWER(ISNULL(status, '')) <> 'rejected';",
                new { Id = id, Name = dto.Name ?? string.Empty, dto.CategoryId, dto.BrandId });
            if (duplicateCount > 0)
            {
                return Conflict(new
                {
                    success = false,
                    message = "A product with the same name, category, and brand already exists."
                });
            }

            product.Name = dto.Name;
            product.Description = dto.Description;
            product.Unit = dto.Unit;
            product.CategoryId = dto.CategoryId;
            product.BrandId = dto.BrandId;
            product.ManufacturerId = dto.ManufacturerId;
            product.Rate = dto.Rate;
            product.ActiveFlag = dto.ActiveFlag;
            product.UpdatedAt = DateTime.UtcNow;

            await repositorysitory.UpdateAsync(product);

            // 🔹 Handle image deletions if any
            if (!string.IsNullOrEmpty(dto.ImageIdsToDelete))
            {
                var imageIdsToDelete = JsonConvert.DeserializeObject<List<int>>(dto.ImageIdsToDelete);
                if (imageIdsToDelete.Count > 0)
                {
                    // Delete the images from the database
                    await repositorysitory.DeleteProductImagesByIdsAsync(id, imageIdsToDelete);
                }
            }

            // 🔹 Handle existing image default status
            if (dto.DefaultExistingImageId.HasValue)
            {
                await repositorysitory.UpdateProductImageDefaultAsync(id, dto.DefaultExistingImageId.Value);
            }
            else if (dto.DefaultImageIndex.HasValue)
            {
                // We are setting a new image as default, so clear any existing defaults first
                await repositorysitory.UpdateProductImageDefaultAsync(id, null);
            }

            // 🔹 Handle new image uploads if any
            if (dto.ImageFiles != null && dto.ImageFiles.Count > 0)
            {
                var uploads = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
                if (!Directory.Exists(uploads))
                    Directory.CreateDirectory(uploads);

                var imageList = new List<ProductImageModel>();

                for (int i = 0; i < dto.ImageFiles.Count; i++)
                {
                    var file = dto.ImageFiles[i];
                    if (file.Length <= 0) continue;

                    var fileName = $"{Guid.NewGuid()}_{file.FileName}";
                    var filePath = Path.Combine(uploads, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await file.CopyToAsync(stream);
                    }

                    imageList.Add(new ProductImageModel
                    {
                        ProductId = id,
                        ImageName = fileName,
                        IsDefault = dto.DefaultImageIndex == i
                    });
                }

                // Insert new images into the database
                await repositorysitory.InsertProductImagesAsync(id, imageList);
            }

            return Ok(product);
        }
        [HttpDelete("{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await repositorysitory.DeleteAsync(id);
            if (!deleted) return NotFound();
            return NoContent();
        }
        [HttpPost("ApproveProduct/{id}")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> ApproveProduct(
    int id,
    [FromBody] ProductDecisionRequest request)
        {
            var email = !string.IsNullOrWhiteSpace(request.Email)
                ? request.Email
                : (User.FindFirstValue(ClaimTypes.Email)
                   ?? User.FindFirstValue("email")
                   ?? User.FindFirstValue("sub")); // Some tokens use sub for email/identity

            if (string.IsNullOrEmpty(email))
                return Unauthorized(new { error = "Administrator email is required" });

            var companyClaim =
                User.FindFirstValue("company_id")
                ?? User.FindFirstValue("CompanyId");

            // Make companyId optional - fallback to 0 if not present (Super Admins might not have one)
            int companyId = 0;
            if (!string.IsNullOrEmpty(companyClaim))
            {
                int.TryParse(companyClaim, out companyId);
            }

            if (_db.State != ConnectionState.Open)
                _db.Open();

            using var tx = _db.BeginTransaction();

            try
            {
                var product = await repositorysitory.GetByIdAsync(id, tx);

                if (request.Action == "Approved")
                {
                    var unapprovedStaticItems = new List<(string Type, int StaticId, int CatalogId, string Value)>();

                    if (product.BrandId > 0)
                    {
                        var b = await _db.QueryFirstOrDefaultAsync<dynamic>(
                            "SELECT static_id AS StaticId, Catalog_id AS CatalogId, ISNULL(static_value, static_data) AS Value, ISNULL(approve_fg, 'Y') AS ApproveFg FROM dbo.static_value WHERE static_id = @Id",
                            new { Id = product.BrandId }, tx);
                        if (b != null && !string.Equals(Convert.ToString(b.ApproveFg), "Y", StringComparison.OrdinalIgnoreCase))
                            unapprovedStaticItems.Add(("Brand", Convert.ToInt32(b.StaticId), Convert.ToInt32(b.CatalogId), Convert.ToString(b.Value) ?? ""));
                    }

                    if (product.ManufacturerId > 0)
                    {
                        var m = await _db.QueryFirstOrDefaultAsync<dynamic>(
                            "SELECT static_id AS StaticId, Catalog_id AS CatalogId, ISNULL(static_value, static_data) AS Value, ISNULL(approve_fg, 'Y') AS ApproveFg FROM dbo.static_value WHERE static_id = @Id",
                            new { Id = product.ManufacturerId }, tx);
                        if (m != null && !string.Equals(Convert.ToString(m.ApproveFg), "Y", StringComparison.OrdinalIgnoreCase))
                            unapprovedStaticItems.Add(("Manufacture", Convert.ToInt32(m.StaticId), Convert.ToInt32(m.CatalogId), Convert.ToString(m.Value) ?? ""));
                    }

                    if (!string.IsNullOrWhiteSpace(product.Unit))
                    {
                        var u = await _db.QueryFirstOrDefaultAsync<dynamic>(@"
                            SELECT TOP 1 s.static_id AS StaticId, s.Catalog_id AS CatalogId, ISNULL(s.static_value, s.static_data) AS Value, ISNULL(s.approve_fg, 'Y') AS ApproveFg
                            FROM dbo.static_value s
                            INNER JOIN dbo.static_value_cataglog c ON c.Catalog_id = s.Catalog_id
                            WHERE LOWER(c.Catalog_Name) = 'units' AND (s.static_value = @Unit OR s.static_data = @Unit)",
                            new { Unit = product.Unit }, tx);
                        if (u != null && !string.Equals(Convert.ToString(u.ApproveFg), "Y", StringComparison.OrdinalIgnoreCase))
                            unapprovedStaticItems.Add(("Unit", Convert.ToInt32(u.StaticId), Convert.ToInt32(u.CatalogId), Convert.ToString(u.Value) ?? ""));
                    }

                    if (unapprovedStaticItems.Count > 0)
                    {
                        if (!request.ApproveNewStaticValues)
                        {
                            tx.Rollback();
                            return Conflict(new
                            {
                                requiresStaticApproval = true,
                                unapprovedItems = unapprovedStaticItems.Select(x => new
                                {
                                    type = x.Type,
                                    staticId = x.StaticId,
                                    catalogId = x.CatalogId,
                                    value = x.Value
                                }),
                                message = "This product uses newly added unapproved Brand/Manufacture/Unit value(s)."
                            });
                        }

                        var idsToApprove = unapprovedStaticItems.Select(x => x.StaticId).Distinct().ToList();
                        await _db.ExecuteAsync(
                            "UPDATE dbo.static_value SET approve_fg = 'Y' WHERE static_id IN @Ids",
                            new { Ids = idsToApprove }, tx);
                    }

                    await repositorysitory.ApproveProductAsync(
                        id,
                        (product.CompanyId ?? companyId),
                        email,
                        request.Remarks ?? "Approved",
                        tx
                    );

                    await repositorysitory.AddProductCreditAsync(
                        (product.CompanyId ?? companyId),
                        product.Id,
                        request.Remarks ?? "Approved",
                        email,
                        tx
                    );

                    // Removed InsertProductNoteAsync call - auditing now handled by ApproveProductAsync via user_logs table
                }
                else if (request.Action == "Rejected")
                {
                    await repositorysitory.RejectProductAsync(
                        id,
                        (product.CompanyId ?? companyId),
                        email,
                        request.Remarks ?? "Rejected",
                        tx
                    );
                }
                else
                {
                    return BadRequest("Invalid action. Use Approve or Reject.");
                }

                tx.Commit();

                if (request.Action == "Approved" || request.Action == "Rejected")
                {
                    try
                    {
                        bool isApproved = request.Action == "Approved";
                        var targetCompanyId = product.CompanyId ?? companyId;
                        var remarksText = string.IsNullOrWhiteSpace(request.Remarks)
                            ? (isApproved ? "Approved by administrator" : "Rejected by administrator")
                            : request.Remarks.Trim();

                        var recipients = (await _db.QueryAsync<(long UserId, long? CompanyId, string? Email, string? FmcToken)>(
                            @"SELECT id AS UserId, company_id AS CompanyId, email AS Email, fmc_token AS FmcToken
                              FROM dbo.users
                              WHERE company_id = @CompanyId
                                AND (email = @CreatedBy OR UPPER(ISNULL(role, '')) = 'CADMIN')",
                            new { CompanyId = targetCompanyId, CreatedBy = product.CreatedBy ?? string.Empty })).ToList();

                        var placeholders = new Dictionary<string, string>
                        {
                            { "#ProductName#", product.Name ?? string.Empty },
                            { "#ProductId#", id.ToString() },
                            { "#Remarks#", remarksText }
                        };

                        foreach (var r in recipients)
                        {
                            long notifId = await _orderRepo.InsertNotificationLogAsync(
                                r.UserId,
                                r.CompanyId,
                                isApproved ? "product_approved" : "product_rejected",
                                $"Product \"{product.Name}\" was {(isApproved ? "approved" : "rejected")}.",
                                "p");

                            if (!string.IsNullOrWhiteSpace(r.FmcToken))
                            {
                                try
                                {
                                    await _fcmService.SendTemplateNotificationAsync(
                                        r.FmcToken,
                                        isApproved ? "PushProductApprovedTemplate" : "PushProductRejectedTemplate",
                                        isApproved ? "Product Approved" : "Product Rejected",
                                        isApproved
                                            ? $"Your product \"{product.Name}\" has been approved."
                                            : $"Your product \"{product.Name}\" was rejected. Reason: {remarksText}",
                                        placeholders,
                                        new Dictionary<string, string>
                                        {
                                            { "type", isApproved ? "product_approved" : "product_rejected" },
                                            { "productId", id.ToString() },
                                            { "url", "/management/products" }
                                        });
                                    await _orderRepo.UpdateNotificationLogStatusAsync(notifId, "s");
                                }
                                catch
                                {
                                    await _orderRepo.UpdateNotificationLogStatusAsync(notifId, "e");
                                }
                            }

                            if (!string.IsNullOrWhiteSpace(r.Email))
                            {
                                try
                                {
                                    var html = await MailHelper.RenderEmailAsync(
                                        _staticValueRepo,
                                        isApproved ? "ProductApprovedEmailTemplate" : "ProductRejectedEmailTemplate",
                                        isApproved ? "Product Approved" : "Product Rejected",
                                        isApproved
                                            ? @"<h3 style=""margin-top:0;color:#0f172a;"">Product Approved</h3><p>Your product <strong>#ProductName#</strong> has been approved and is now live.</p>"
                                            : @"<h3 style=""margin-top:0;color:#0f172a;"">Product Rejected</h3><p>Your product <strong>#ProductName#</strong> was rejected.</p><p><strong>Reason:</strong> #Remarks#</p>",
                                        placeholders);
                                    await _emailService.SendAsync(
                                        r.Email,
                                        isApproved ? $"Product Approved: {product.Name}" : $"Product Rejected: {product.Name}",
                                        html);
                                }
                                catch { }
                            }
                        }
                    }
                    catch
                    {
                        // Do not fail decision if notification delivery fails
                    }
                }

                // If product was approved, release any pending orders waiting on this product
                // once all products in those orders are approved
                if (request.Action == "Approved")
                {
                    try
                    {
                        const string releaseSql = @"
                            SELECT DISTINCT o.id AS OrderId, o.order_number AS OrderNumber
                            FROM dbo.orders o
                            JOIN dbo.order_items oi ON o.id = oi.order_id
                            WHERE oi.product_id = @ProductId
                              AND LOWER(ISNULL(o.status, '')) = 'pending'
                              AND NOT EXISTS (
                                  SELECT 1
                                  FROM dbo.order_items oi2
                                  JOIN dbo.products p2 ON oi2.product_id = p2.id
                                  WHERE oi2.order_id = o.id
                                    AND UPPER(ISNULL(p2.status, 'PENDING')) <> 'APPROVED'
                              );";

                        var ordersToRelease = (await _db.QueryAsync<(long OrderId, string OrderNumber)>(
                            releaseSql,
                            new { ProductId = id }
                        )).ToList();

                        foreach (var ord in ordersToRelease)
                        {
                            await _db.ExecuteAsync(
                                "UPDATE dbo.orders SET status = 'processing' WHERE id = @OrderId;",
                                new { ord.OrderId }
                            );
                            await _orderService.SendFcmNotificationsForOrderAsync(ord.OrderId, ord.OrderNumber ?? ord.OrderId.ToString());
                        }
                    }
                    catch
                    {
                        // Do not fail product approval if notification/release encounters a transient issue
                    }
                }

                return Ok(new
                {
                    productId = id,
                    action = request.Action
                });
            }
            catch (Exception ex)
            {
                tx.Rollback();
                return StatusCode(500, new
                {
                    error = "Operation failed",
                    details = ex.Message
                });
            }
        }
        [HttpGet("search")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> SearchProducts([FromQuery] string? categoryIds,[FromQuery] string? keyword)
        {
            var companyIdClaim = HttpContext.User.GetClaimValue("company_id");
            long? companyId = null;
            if (!string.IsNullOrWhiteSpace(companyIdClaim) && long.TryParse(companyIdClaim, out var parsedId))
            {
                companyId = parsedId;
            }

            var data = await repositorysitory.SearchProductsAsync(categoryIds, keyword, companyId);

            // Filter data: return approved products OR non-rejected products added by the same company
            var filteredData = data.Where(p =>
                (p.Status != null && p.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase)) ||
                (
                    companyId.HasValue &&
                    p.CompanyId == companyId &&
                    !string.Equals(p.Status, "Rejected", StringComparison.OrdinalIgnoreCase)
                )
            ).ToList();

            return Ok(new
            {
                success = true,
                count = filteredData.Count,
                data = filteredData
            });
        }
    }

}
