using Marketplace.Model.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.ProductService
{
    public interface IProductService
    {
        Task<int> AddReviewAsync(ProductReview review);
        Task<PagedResult<ProductModel>> GetPaginatedAsync(int pageNumber, int pageSize, int? categoryId = null, long? companyId = null, long? brandId = null, long? manufacturerId = null, string? keyword = null, bool? activeFlag = null, string? createdBy = null, long? filterByAssignedCompanyId = null);
        Task<object> GetDashboardStatsAsync(bool myProducts, string? userEmail, long? companyId);
        Task<IEnumerable<ProductModel>> GetAllAsync();
        Task<List<CategoryDto>> GetAllCategoryAsync(long? companyId = null);
        Task<ProductModel?> GetByIdAsync(int id);
        Task<long> AddCategoryAsync(CreateCategoryDto dto, string? imageUrl);
        Task MoveCategoryAsync(MoveCategoryDto dto);
        Task<string> GetCategoryTreeJsonAsync();
        Task<IEnumerable<CategoryDto>> GetCategoryChildrenAsync(long? parentId);
        Task<CategoryDto?> GetCategoryByIdAsync(long id);
        Task<bool> UpdateCategoryAsync(int id, CreateCategoryDto dto, string? imageUrl);
        Task<bool> DuplicateProductExistsAsync(string name, int categoryId, int brandId, int? excludeId = null);
        Task<int> CreateAsync(ProductModel product);
        Task<bool> UpdateAsync(ProductModel product);
        Task<bool> DeleteAsync(int id);
        Task InsertProductImagesAsync(int productId, List<ProductImageModel> images);
        Task DeleteProductImagesByIdsAsync(int productId, List<int> imageIds);
        Task UpdateProductImageDefaultAsync(int productId, int? defaultImageId);
        Task NotifyAdminsProductAddedAsync(ProductModel product, string? userEmail);
        Task<(bool Found, bool RequiresStaticApproval, List<(string Type, int StaticId, int CatalogId, string Value)> UnapprovedItems, ProductModel? Product)> ProcessApprovalActionAsync(
            int id, int actorCompanyId, string actorEmail, string action, string? remarks, bool approveNewStaticValues);
        Task NotifyProductApprovalAndReleaseOrdersAsync(int productId, ProductModel product, int actorCompanyId, string action, string? remarks);
        Task<bool> ApproveProductAsync(long productId, string approvedBy, string details);
        Task<IEnumerable<ProductModel>> SearchProductsAsync(string? categoryIds, string? keyword, long? companyId);
        Task<List<CategoryDto>> GetParentChildAsync(int parentId = 0, long? companyId = null);
    }
}
