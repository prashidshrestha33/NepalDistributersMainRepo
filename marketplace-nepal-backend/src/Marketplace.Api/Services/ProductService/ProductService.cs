using Marketpalce.Repository.Repositories.OrderRepo;
using Marketpalce.Repository.Repositories.ProductRepo;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketplace.Api.Services.EmailService;
using Marketplace.Api.Services.FcmNotificationService;
using Marketplace.Api.Services.Helper;
using Marketplace.Api.Services.Order;
using Marketplace.Model.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.ProductService
{
    public class ProductService : IProductService
    {
        private readonly IProductRepository _repo;
        private readonly IOrderService _orderService;
        private readonly IFcmNotificationService _fcmService;
        private readonly IOrderRepository _orderRepo;
        private readonly IEmailService _emailService;
        private readonly IStaticValueRepository _staticValueRepo;

        public ProductService(
            IProductRepository repo,
            IOrderService orderService,
            IFcmNotificationService fcmService,
            IOrderRepository orderRepo,
            IEmailService emailService,
            IStaticValueRepository staticValueRepo)
        {
            _repo = repo;
            _orderService = orderService;
            _fcmService = fcmService;
            _orderRepo = orderRepo;
            _emailService = emailService;
            _staticValueRepo = staticValueRepo;
        }

        public Task<int> AddReviewAsync(ProductReview review) => _repo.AddReviewAsync(review);

        public Task<PagedResult<ProductModel>> GetPaginatedAsync(int pageNumber, int pageSize, int? categoryId = null, long? companyId = null, long? brandId = null, long? manufacturerId = null, string? keyword = null, bool? activeFlag = null, string? createdBy = null, long? filterByAssignedCompanyId = null)
            => _repo.GetPaginatedAsync(pageNumber, pageSize, categoryId, companyId, brandId, manufacturerId, keyword, activeFlag, createdBy, filterByAssignedCompanyId);

        public async Task<object> GetDashboardStatsAsync(bool myProducts, string? userEmail, long? companyId)
        {
            var (totalCount, approvedCount, waitingCount, rejectedCount, topBrands, topManufacturers) =
                await _repo.GetDashboardStatsAsync(myProducts, userEmail, companyId);

            return new
            {
                globalCatalogCount = totalCount,
                myProductsCount = approvedCount,
                waitingApprovalCount = waitingCount,
                rejectedCount = rejectedCount,
                topBrands = topBrands,
                topManufacturers = topManufacturers
            };
        }

        public Task<IEnumerable<ProductModel>> GetAllAsync() => _repo.GetAllAsync();
        public Task<List<CategoryDto>> GetAllCategoryAsync(long? companyId = null) => _repo.GetAllCategoryAsync(companyId);
        public async Task<ProductModel?> GetByIdAsync(int id) => await _repo.GetByIdAsync(id);
        public Task<long> AddCategoryAsync(CreateCategoryDto dto, string? imageUrl) => _repo.AddCatagoryAsync(dto, imageUrl);
        public Task MoveCategoryAsync(MoveCategoryDto dto) => _repo.MoveCatagoryAsync(dto);
        public Task<string> GetCategoryTreeJsonAsync() => _repo.GetCatagoryTreeJsonAsync();
        public Task<IEnumerable<CategoryDto>> GetCategoryChildrenAsync(long? parentId) => _repo.GetCatagoryChildrenAsync(parentId);
        public Task<CategoryDto?> GetCategoryByIdAsync(long id) => _repo.GetCatagoryByIdAsync(id);
        public Task<bool> UpdateCategoryAsync(int id, CreateCategoryDto dto, string? imageUrl) => _repo.UpdateCategoryAsync(id, dto, imageUrl);
        public Task<bool> DuplicateProductExistsAsync(string name, int categoryId, int brandId, int? excludeId = null) => _repo.DuplicateProductExistsAsync(name, categoryId, brandId, excludeId);
        public Task<int> CreateAsync(ProductModel product) => _repo.CreateAsync(product);
        public Task<bool> UpdateAsync(ProductModel product) => _repo.UpdateAsync(product);
        public Task<bool> DeleteAsync(int id) => _repo.DeleteAsync(id);
        public Task InsertProductImagesAsync(int productId, List<ProductImageModel> images) => _repo.InsertProductImagesAsync(productId, images);
        public Task DeleteProductImagesByIdsAsync(int productId, List<int> imageIds) => _repo.DeleteProductImagesByIdsAsync(productId, imageIds);
        public Task UpdateProductImageDefaultAsync(int productId, int? defaultImageId) => _repo.UpdateProductImageDefaultAsync(productId, defaultImageId);
        public Task<bool> ApproveProductAsync(long productId, string approvedBy, string details) => _repo.ApproveProductAsync(productId, approvedBy, details);
        public Task<IEnumerable<ProductModel>> SearchProductsAsync(string? categoryIds, string? keyword, long? companyId) => _repo.SearchProductsAsync(categoryIds, keyword, companyId);
        public Task<List<CategoryDto>> GetParentChildAsync(int parentId = 0, long? companyId = null) => _repo.GetparentChild(parentId, companyId);

        public async Task NotifyAdminsProductAddedAsync(ProductModel product, string? userEmail)
        {
            try
            {
                var admins = await _repo.GetAdminNotificationRecipientsAsync();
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
                                "New Product Added for Approval",
                                @"<h3 style=""margin-top:0;color:#0f172a;"">New Product Submitted</h3>
                                  <p>A new product <strong>#ProductName#</strong> (ID ##ProductId#) was added by <strong>#CreatedBy#</strong> and is awaiting your approval.</p>",
                                placeholders);
                            await _emailService.SendAsync(admin.Email, $"New Product Added: {product.Name}", html);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        public Task<(bool Found, bool RequiresStaticApproval, List<(string Type, int StaticId, int CatalogId, string Value)> UnapprovedItems, ProductModel? Product)> ProcessApprovalActionAsync(
            int id, int actorCompanyId, string actorEmail, string action, string? remarks, bool approveNewStaticValues)
            => _repo.ProcessApprovalActionAsync(id, actorCompanyId, actorEmail, action, remarks, approveNewStaticValues);

        public async Task NotifyProductApprovalAndReleaseOrdersAsync(int productId, ProductModel product, int actorCompanyId, string action, string? remarks)
        {
            try
            {
                bool isApproved = action == "Approved";
                var targetCompanyId = product.CompanyId ?? actorCompanyId;
                var remarksText = string.IsNullOrWhiteSpace(remarks)
                    ? (isApproved ? "Approved by administrator" : "Rejected by administrator")
                    : remarks.Trim();

                var recipients = await _repo.GetProductApprovalRecipientsAsync(targetCompanyId, product.CreatedBy);
                var placeholders = new Dictionary<string, string>
                {
                    { "#ProductName#", product.Name ?? string.Empty },
                    { "#ProductId#", productId.ToString() },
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
                                $"Your product \"{product.Name}\" has been {(isApproved ? "approved" : "rejected")}.",
                                placeholders,
                                new Dictionary<string, string>
                                {
                                    { "type", isApproved ? "product_approved" : "product_rejected" },
                                    { "productId", productId.ToString() },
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
                                    ? @"<h3 style=""margin-top:0;color:#059669;"">Product Approved</h3>
                                        <p>Your product <strong>#ProductName#</strong> (ID ##ProductId#) has been approved.</p>
                                        <p>Remarks: #Remarks#</p>"
                                    : @"<h3 style=""margin-top:0;color:#dc2626;"">Product Rejected</h3>
                                        <p>Your product <strong>#ProductName#</strong> (ID ##ProductId#) was rejected.</p>
                                        <p>Reason: #Remarks#</p>",
                                placeholders);
                            await _emailService.SendAsync(r.Email, $"Product {(isApproved ? "Approved" : "Rejected")}: {product.Name}", html);
                        }
                        catch { }
                    }
                }
            }
            catch { }

            if (action == "Approved")
            {
                try
                {
                    var ordersToRelease = await _repo.ReleasePendingOrdersForApprovedProductAsync(productId);
                    foreach (var ord in ordersToRelease)
                    {
                        await _orderService.SendFcmNotificationsForOrderAsync(ord.OrderId, ord.OrderNumber ?? ord.OrderId.ToString());
                    }
                }
                catch { }
            }
        }
    }
}
