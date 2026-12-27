using Marketplace.Api.Models;
using Marketplace.Api.Services.Helper;
using Marketplace.Api.Services.ProductService;
using Marketplace.Model.Models;
using Marketplace.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Marketplace.Api.Filters;

namespace Marketplace.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ProductController : ControllerBase
    {
        private readonly IProductService _productService;
        private ModuleToCommon moduleToCommon = new ModuleToCommon();
        public ProductController(IProductService productService)
        {
            _productService = productService ?? throw new ArgumentNullException(nameof(productService));
        }
        [HttpPost("Review")]
        public async Task<IActionResult> AddReview([FromBody] ProductReview review)
        {
            var result = await _productService.AddReviewAsync(review);

            if (result > 0)
            {
                return Ok(new { message = "Review saved successfully" });
            }

            return BadRequest("Failed to save review");
        }

        [HttpGet]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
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

            var result = await _productService.GetPaginatedAsync(page, pageSize, categoryId, companyId, brandId, manufacturerId, keyword, activeFlag, userEmail, GetNonAdminCompanyId());
            return Ok(ApiResponse<Marketplace.Model.Models.PagedResult<ProductModel>>.Ok(result));
        }

        [HttpGet("stats")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetDashboardStats([FromQuery] bool myProducts = false, [FromQuery] long? companyId = null)
        {
            try
            {
                string? userEmail = null;
                if (myProducts)
                {
                    userEmail = User.FindFirstValue(ClaimTypes.Email)
                               ?? User.FindFirstValue("email")
                               ?? User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");
                }

                var stats = await _productService.GetDashboardStatsAsync(myProducts, userEmail, companyId);
                return Ok(stats);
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
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<ActionResult<IEnumerable<CategoryDto>>> GetAllCategory()
            => Ok(await _productService.GetAllCategoryAsync(GetNonAdminCompanyId()));

        [HttpGet("GetAllCategorybyparentid")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<ActionResult<IEnumerable<CategoryDto>>> GetAllCategorybyparentid([FromQuery] int parentId)
            => Ok(await _productService.GetParentChildAsync(parentId, GetNonAdminCompanyId()));
        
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

                var id = await _productService.AddCategoryAsync(dto, imageUrl);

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
                var existingCategory = await _productService.GetCategoryByIdAsync(id);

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

                await _productService.UpdateCategoryAsync(id, dto, imageUrl);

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
                await _productService.MoveCategoryAsync(dto);
                return NoContent();
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpGet("tree")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> CatagoryTree()
        {
            var nonAdminCompanyId = GetNonAdminCompanyId();
            if (nonAdminCompanyId.HasValue)
            {
                var cats = await _productService.GetAllCategoryAsync(nonAdminCompanyId);
                return Ok(ApiResponse<List<CategoryDto>>.Ok(cats));
            }
            var json = await _productService.GetCategoryTreeJsonAsync();
            return Content(json, "application/json");
        }

        [HttpGet("children")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> CatagoryChildren([FromQuery] long? parentId)
        {
            var list = await _productService.GetCategoryChildrenAsync(parentId);
            return Ok(list);
        }

        [HttpGet("{id:long}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetCatagoryById(long id)
        {
            var item = await _productService.GetCategoryByIdAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        [HttpGet("Update/{id:int}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetProductById(int id)
        {
            var item = await _productService.GetByIdAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        [HttpGet("GetCatagory/{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<ActionResult<ProductModel>> GetCatagory(int id)
        {
            var prod = await _productService.GetByIdAsync(id);
            if (prod == null) return NotFound();
            return Ok(prod);
        }

        [HttpPost("AddProduct")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> AddProducts([FromForm] ProductModels dto)
        {
            var companyIdClaim = User.FindFirst("company_id");
            if (companyIdClaim == null)
                return Unauthorized();

            int companyId = int.Parse(companyIdClaim.Value);
            string? userEmail = User.FindFirstValue(ClaimTypes.Email)
                             ?? User.FindFirstValue("email")
                             ?? User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");

            if (await _productService.DuplicateProductExistsAsync(dto.Name ?? string.Empty, dto.CategoryId, dto.BrandId))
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

            product.Id = await _productService.CreateAsync(product);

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

                    await _productService.InsertProductImagesAsync(product.Id, imageList);
                }
            }
            catch
            {
                throw;
            }

            await _productService.NotifyAdminsProductAddedAsync(product, userEmail);

            return Ok(product);
        }

        [HttpPost("{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor", Roles = "admin,editor")]
        public async Task<IActionResult> UpdateProduct(int id, [FromForm] ProductModels dto)
        {
            var product = await _productService.GetByIdAsync(id);
            if (product == null) return NotFound();

            if (await _productService.DuplicateProductExistsAsync(dto.Name ?? string.Empty, dto.CategoryId, dto.BrandId, id))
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

            await _productService.UpdateAsync(product);

            // 🔹 Handle image deletions if any
            if (!string.IsNullOrEmpty(dto.ImageIdsToDelete))
            {
                var imageIdsToDelete = JsonConvert.DeserializeObject<List<int>>(dto.ImageIdsToDelete);
                if (imageIdsToDelete.Count > 0)
                {
                    await _productService.DeleteProductImagesByIdsAsync(id, imageIdsToDelete);
                }
            }

            // 🔹 Handle existing image default status
            if (dto.DefaultExistingImageId.HasValue)
            {
                await _productService.UpdateProductImageDefaultAsync(id, dto.DefaultExistingImageId.Value);
            }
            else if (dto.DefaultImageIndex.HasValue)
            {
                // We are setting a new image as default, so clear any existing defaults first
                await _productService.UpdateProductImageDefaultAsync(id, null);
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
                await _productService.InsertProductImagesAsync(id, imageList);
            }

            return Ok(product);
        }
        [HttpDelete("{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor", Roles = "admin,editor")]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await _productService.DeleteAsync(id);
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
                   ?? User.FindFirstValue("sub"));

            if (string.IsNullOrEmpty(email))
                return Unauthorized(new { error = "Administrator email is required" });

            if (request.Action != "Approved" && request.Action != "Rejected")
                return BadRequest("Invalid action. Use Approve or Reject.");

            var companyClaim =
                User.FindFirstValue("company_id")
                ?? User.FindFirstValue("CompanyId");

            int companyId = 0;
            if (!string.IsNullOrEmpty(companyClaim))
                int.TryParse(companyClaim, out companyId);

            try
            {
                var (found, requiresStaticApproval, unapprovedItems, product) =
                    await _productService.ProcessApprovalActionAsync(
                        id, companyId, email, request.Action, request.Remarks, request.ApproveNewStaticValues);

                if (!found || product == null)
                    return NotFound(new { error = "Product not found" });

                if (requiresStaticApproval)
                {
                    return Conflict(new
                    {
                        requiresStaticApproval = true,
                        unapprovedItems = unapprovedItems.Select(x => new
                        {
                            type = x.Type,
                            staticId = x.StaticId,
                            catalogId = x.CatalogId,
                            value = x.Value
                        }),
                        message = "This product uses newly added unapproved Brand/Manufacture/Unit value(s)."
                    });
                }

                await _productService.NotifyProductApprovalAndReleaseOrdersAsync(
                    id, product, companyId, request.Action, request.Remarks);

                return Ok(new
                {
                    productId = id,
                    action = request.Action
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    error = "Operation failed",
                    details = ex.Message
                });
            }
        }
        [HttpGet("search")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> SearchProducts([FromQuery] string? categoryIds, [FromQuery] string? keyword)
        {
            var companyIdClaim = HttpContext.User.GetClaimValue("company_id");
            long? companyId = null;
            if (!string.IsNullOrWhiteSpace(companyIdClaim) && long.TryParse(companyIdClaim, out var parsedId))
            {
                companyId = parsedId;
            }

            var data = await _productService.SearchProductsAsync(categoryIds, keyword, companyId);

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
