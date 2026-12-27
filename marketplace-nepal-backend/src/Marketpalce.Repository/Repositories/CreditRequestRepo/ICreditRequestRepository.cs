using Marketplace.Model.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.CreditRequestRepo
{
    public interface ICreditRequestRepository
    {
        Task<List<(string StaticValueKey, string StaticData, string StaticDesc)>> GetCreditConfigRowsAsync();
        Task<decimal> GetCreditUnitPriceAsync();
        Task<long> InsertCreditRequestAsync(long companyId, long? userId, int quantity, decimal unitPrice, decimal totalPrice, string? remarks);
        Task<long> InsertReceiptUploadAsync(long companyId, long requestId, long? userId, string imageFileName);
        Task UpdateRequestImageAsync(long requestId, long imageId, bool resetPending = false);
        Task<string?> GetCompanyNameAsync(long companyId);
        Task<List<CreditRecipientDto>> GetAdminRecipientsAsync();
        Task<long?> GetOwnerCompanyIdAsync(long requestId);
        Task<IEnumerable<dynamic>> GetAllCreditRequestsAsync();
        Task<CreditRequestRowDto?> GetCreditRequestByIdAsync(long requestId);
        Task ApproveRequestAndAddCreditsAsync(long requestId, long companyId, int finalQty, decimal finalPrice, string adminEmail);
        Task<List<CreditRecipientDto>> GetApprovalRecipientsAsync(long requestId, long companyId);
        Task<CreditIssueInfoDto?> GetIssueInfoAsync(long requestId);
    }
}
