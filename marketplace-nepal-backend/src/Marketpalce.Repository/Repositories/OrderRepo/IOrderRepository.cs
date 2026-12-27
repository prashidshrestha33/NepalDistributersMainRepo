using Marketplace.Model.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.OrderRepo
{
    public interface IOrderRepository
    {
        Task<IEnumerable<OrderModel>> GetOrdersAsync(long? buyerCompanyId = null, long? sellerCompanyId = null, string? status = null, DateTime? fromDate = null, DateTime? toDate = null);
        Task<OrderDetailsDto> GetOrderDetailsAsync(long orderId);
        Task<long> CreateOrderAsync(OrderRequestDto request);
        Task<long> UpdateOrderAsync(long orderId, OrderRequestDto request);
        Task<long> DeleteOrderAsync(long orderId);
        Task<IEnumerable<QuotationRequestItemDto>> GetSellerRequestsAsync(long sellerCompanyId);
        Task<long> SubmitQuoteAsync(SubmitQuoteRequest req); 
        Task<bool> SubmitBulkQuoteAsync(SubmitBulkQuoteRequest req);
        Task<IEnumerable<SentQuotationDto>> GetSentQuotationsAsync(long sellerCompanyId);
        Task<BuyerQuotationDashboardDto> GetBuyerQuotationsAsync(long buyerCompanyId);
        Task<dynamic> ApproveQuoteAsync(long quoteId, long buyerCompanyId);
        Task<dynamic> RejectQuoteAsync(long quoteId);
        Task<IEnumerable<SellerConfirmedOrderDto>> GetSellerConfirmedOrdersAsync(long sellerCompanyId);
        Task<IEnumerable<SellerConfirmedOrderDto>> GetBuyerConfirmedOrdersAsync(long buyerCompanyId);
        Task<bool> UpdateOrderStatusTrackAsync(long orderId, string status);
        Task<IEnumerable<FcmRecipientDto>> GetFcmRecipientsForOrderCategoriesAsync(long orderId);
        Task<long> InsertNotificationLogAsync(long userId, long? companyId, string type, string payload, string isRead);
        Task UpdateNotificationLogStatusAsync(long notificationId, string isRead);
        Task ClearStaleFcmTokenAsync(string fcmToken);
        Task<(long RequestId, string Outcome)> CreateBuyerCustomRequestAsync(BuyerCustomRequestDto req);
        Task<IEnumerable<BuyerCustomRequestViewDto>> GetSellerCustomRequestsAsync(long sellerCompanyId);
        Task<string> ApproveBuyerCustomRequestAsync(long requestId, long sellerCompanyId, decimal? deliveryCharge = null, List<BuyerCustomRequestItemInput>? expectedItems = null);
        Task<string> RejectBuyerCustomRequestAsync(long requestId, long sellerCompanyId, List<BuyerCustomRequestItemInput>? expectedItems = null);
        Task<IEnumerable<BuyerCustomRequestViewDto>> GetBuyerCustomRequestsForBuyerAsync(long buyerCompanyId);
        Task<bool> BuyerApproveCustomRequestAsync(long requestId, long buyerCompanyId);
        Task<bool> BuyerRejectCustomRequestAsync(long requestId, long buyerCompanyId);
        Task<(int NewRequestsCount, int NewBidsCount, List<dynamic> RecentRequests, List<dynamic> RecentBids)> GetLoginActivitySummaryAsync(long companyId, string companyType, DateTimeOffset since);
        Task<IEnumerable<dynamic>> GetAdminTransactionsAsync();
        Task<(int SellerRequired, int BuyerRequired)> GetCreditRequirementsAsync();
        Task<int> GetCompanyCreditsAsync(long companyId);
        Task<long?> GetQuoteSellerCompanyIdAsync(long quoteId);
        Task<long?> GetCustomRequestBuyerCompanyIdAsync(long requestId);
        Task<long?> GetCustomRequestSellerCompanyIdAsync(long requestId);
    }

}
