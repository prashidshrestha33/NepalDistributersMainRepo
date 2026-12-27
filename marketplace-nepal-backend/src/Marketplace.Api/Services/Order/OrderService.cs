using Dapper;
using Marketpalce.Repository.Repositories.OrderRepo;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketplace.Api.Models;
using Marketplace.Api.Services.EmailService;
using Marketplace.Api.Services.FcmNotificationService;
using Marketplace.Api.Services.Helper;
using Marketplace.Model.Models;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
namespace Marketplace.Api.Services.Order
{
    public interface IOrderService
    {
        Task<IEnumerable<OrderModel>> GetAllOrdersAsync(long? buyerId = null, long? sellerId = null, string? status = null);
        Task<OrderDetailsDto> GetOrderByIdAsync(long orderId);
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
        Task SendFcmNotificationsForOrderAsync(long orderId, string orderNumber);
        Task<(long RequestId, string Outcome)> CreateBuyerCustomRequestAsync(BuyerCustomRequestDto req);
        Task<IEnumerable<BuyerCustomRequestViewDto>> GetSellerCustomRequestsAsync(long sellerCompanyId);
        Task<string> ApproveBuyerCustomRequestAsync(long requestId, long sellerCompanyId, decimal? deliveryCharge = null, List<BuyerCustomRequestItemInput>? expectedItems = null);
        Task<string> RejectBuyerCustomRequestAsync(long requestId, long sellerCompanyId, List<BuyerCustomRequestItemInput>? expectedItems = null);
        Task<IEnumerable<BuyerCustomRequestViewDto>> GetBuyerCustomRequestsForBuyerAsync(long buyerCompanyId);
        Task<bool> BuyerApproveCustomRequestAsync(long requestId, long buyerCompanyId);
        Task<bool> BuyerRejectCustomRequestAsync(long requestId, long buyerCompanyId);
        Task<(int NewRequestsCount, int NewBidsCount, List<dynamic> RecentRequests, List<dynamic> RecentBids)> GetLoginActivitySummaryAsync(long companyId, string companyType, DateTimeOffset since);
        Task<IEnumerable<dynamic>> GetAdminTransactionsAsync();
        Task<string?> ValidateCreditsAsync(long? sellerCompanyId, long? buyerCompanyId);
        Task<string?> ValidateQuoteApprovalCreditsAsync(long quoteId, long buyerCompanyId);
        Task<string?> ValidateSellerCustomRequestCreditsAsync(long requestId, long sellerCompanyId);
        Task<string?> ValidateBuyerCustomRequestCreditsAsync(long requestId, long buyerCompanyId);

    }

    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _repository;
        private readonly IFcmNotificationService _fcmService;
        private readonly IEmailService _emailService;
        private readonly IStaticValueRepository _staticValueRepo;
        private readonly IDbConnection _db;

        public OrderService(
            IOrderRepository repository,
            IFcmNotificationService fcmService,
            IEmailService emailService,
            IStaticValueRepository staticValueRepo,
            IDbConnection db)
        {
            _repository = repository;
            _fcmService = fcmService;
            _emailService = emailService;
            _staticValueRepo = staticValueRepo;
            _db = db;
        }

        public async Task<IEnumerable<OrderModel>> GetAllOrdersAsync(long? buyerId = null, long? sellerId = null, string? status = null)
        {
            return await _repository.GetOrdersAsync(buyerId, sellerId, status);
        }

        public async Task<OrderDetailsDto> GetOrderByIdAsync(long orderId)
        {
            return await _repository.GetOrderDetailsAsync(orderId);
        }

        public async Task<long> CreateOrderAsync(OrderRequestDto request)
        {
            // Business Logic Check Example
            if (request.GrandTotal < 0)
                throw new System.ArgumentException("Grand Total cannot be negative.");

            var orderId = await _repository.CreateOrderAsync(request);

            // Only notify if status is processing and notification bypass is not explicitly requested
            if (string.Equals(request.Status, "processing", StringComparison.OrdinalIgnoreCase) && request.PreventNotification != true)
            {
                await SendFcmNotificationsForOrderAsync(orderId, request.OrderNumber);
            }

            return orderId;
        }

        public async Task SendFcmNotificationsForOrderAsync(long orderId, string orderNumber)
        {
            try
            {
                var recipients = await _repository.GetFcmRecipientsForOrderCategoriesAsync(orderId);
                string orderIdentifier = !string.IsNullOrEmpty(orderNumber) ? orderNumber : orderId.ToString();
                
                foreach (var recipient in recipients)
                {
                    if (!string.IsNullOrWhiteSpace(recipient.FmcToken))
                    {
                        long notificationId = 0;
                        try
                        {
                            // 1. Insert notification with pending status 'p'
                            notificationId = await _repository.InsertNotificationLogAsync(
                                recipient.UserId,
                                recipient.CompanyId,
                                "pn",
                                recipient.FmcToken,
                                "p"
                            );

                            // 2. Send FCM notification
                            await _fcmService.SendOrderNotificationAsync(
                                recipient.FmcToken,
                                orderId.ToString(),
                                orderIdentifier
                            );

                            // 3. Update status to sent 's'
                            await _repository.UpdateNotificationLogStatusAsync(notificationId, "s");
                        }
                        catch (System.Exception ex)
                        {
                            if (notificationId > 0)
                            {
                                try { await _repository.UpdateNotificationLogStatusAsync(notificationId, "e"); } catch { }
                            }
                            if (ex is FirebaseAdmin.Messaging.FirebaseMessagingException fcmEx &&
                                (fcmEx.MessagingErrorCode == FirebaseAdmin.Messaging.MessagingErrorCode.Unregistered ||
                                 fcmEx.MessagingErrorCode == FirebaseAdmin.Messaging.MessagingErrorCode.InvalidArgument ||
                                 fcmEx.MessagingErrorCode == FirebaseAdmin.Messaging.MessagingErrorCode.ThirdPartyAuthError ||
                                 ex.Message.Contains("third party webpush service", System.StringComparison.OrdinalIgnoreCase)))
                            {
                                try { await _repository.ClearStaleFcmTokenAsync(recipient.FmcToken); } catch { }
                            }
                            System.Console.WriteLine($"Error sending push notification to token {recipient.FmcToken}: {ex.Message}");
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(recipient.Email))
                    {
                        try
                        {
                            var html = await MailHelper.RenderEmailAsync(
                                _staticValueRepo,
                                "NewOrderEmailTemplate",
                                "New Order Received",
                                @"<h3 style=""margin-top:0;color:#0f172a;"">New Order Placed</h3>
                                  <p>Order <strong>##OrderNumber#</strong> has been placed for products in your assigned category.</p>
                                  <p>Please sign in to submit your quotation.</p>",
                                new Dictionary<string, string>
                                {
                                    { "#OrderNumber#", orderIdentifier },
                                    { "#OrderId#", orderId.ToString() }
                                });
                            await _emailService.SendAsync(recipient.Email, $"New Order #{orderIdentifier}", html);
                        }
                        catch { }
                    }
                }
            }
            catch (System.Exception ex)
            {
                // Ensure overall notification failure doesn't fail order creation
                System.Console.WriteLine($"Error retrieving FCM tokens or sending notifications: {ex.Message}");
            }
        }

        public async Task<long> UpdateOrderAsync(long orderId, OrderRequestDto request)
        {
            return await _repository.UpdateOrderAsync(orderId, request);
        }

        public async Task<long> DeleteOrderAsync(long orderId)
        {
            return await _repository.DeleteOrderAsync(orderId);
        }
        public async Task<IEnumerable<QuotationRequestItemDto>> GetSellerRequestsAsync(long sellerCompanyId)
        {
            return await _repository.GetSellerRequestsAsync(sellerCompanyId);
        }
        public async Task<long> SubmitQuoteAsync(SubmitQuoteRequest req)
        {
            return await _repository.SubmitQuoteAsync(req);
        }
        public async Task<bool> SubmitBulkQuoteAsync(SubmitBulkQuoteRequest req)
        {
            var result = await _repository.SubmitBulkQuoteAsync(req);
            if (result && req.Items != null && req.Items.Any())
            {
                try
                {
                    var orderIds = req.Items.Select(i => i.OrderId).Distinct().ToList();
                    var buyers = (await _db.QueryAsync<(long OrderId, string OrderNumber, long UserId, long CompanyId, string? Email, string? FmcToken)>(@"
                        SELECT DISTINCT o.id AS OrderId, ISNULL(o.order_number, CONCAT('ORD-', o.id)) AS OrderNumber,
                               u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                        FROM dbo.orders o
                        INNER JOIN dbo.users u ON u.company_id = o.buyer_company_id
                        WHERE o.id IN @OrderIds", new { OrderIds = orderIds })).ToList();

                    foreach (var b in buyers)
                    {
                        var placeholders = new Dictionary<string, string>
                        {
                            { "#OrderNumber#", b.OrderNumber },
                            { "#OrderId#", b.OrderId.ToString() }
                        };
                        if (!string.IsNullOrWhiteSpace(b.FmcToken))
                        {
                            long notifId = 0;
                            try
                            {
                                notifId = await _repository.InsertNotificationLogAsync(
                                    b.UserId, b.CompanyId, "bid_received", b.FmcToken, "p");
                                await _fcmService.SendTemplateNotificationAsync(
                                    b.FmcToken,
                                    "PushBidReceivedTemplate",
                                    "New Bid Received",
                                    $"You received a new seller bid for Order #{b.OrderNumber}.",
                                    placeholders,
                                    new Dictionary<string, string>
                                    {
                                        { "type", "bid_received" },
                                        { "orderId", b.OrderId.ToString() },
                                        { "orderNumber", b.OrderNumber },
                                        { "url", "/management/BuyerBids" }
                                    });
                                await _repository.UpdateNotificationLogStatusAsync(notifId, "s");
                            }
                            catch
                            {
                                if (notifId > 0) try { await _repository.UpdateNotificationLogStatusAsync(notifId, "e"); } catch { }
                            }
                        }
                        if (!string.IsNullOrWhiteSpace(b.Email))
                        {
                            try
                            {
                                var html = await MailHelper.RenderEmailAsync(
                                    _staticValueRepo,
                                    "BidReceivedEmailTemplate",
                                    "New Bid Received",
                                    @"<h3 style=""margin-top:0;color:#0f172a;"">New Seller Bid Received</h3>
                                      <p>A seller has submitted a bid for your Order <strong>##OrderNumber#</strong>.</p>
                                      <p>Sign in to compare bids and accept the best offer.</p>",
                                    placeholders);
                                await _emailService.SendAsync(b.Email, $"New Bid for Order #{b.OrderNumber}", html);
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
            return result;
        }
        public async Task<IEnumerable<SentQuotationDto>> GetSentQuotationsAsync(long sellerCompanyId)
        {
            return await _repository.GetSentQuotationsAsync(sellerCompanyId);
        }
        public async Task<BuyerQuotationDashboardDto> GetBuyerQuotationsAsync(long buyerCompanyId)
        {
            return await _repository.GetBuyerQuotationsAsync(buyerCompanyId);
        }
        public async Task<dynamic> ApproveQuoteAsync(long quoteId, long buyerCompanyId)
        {
            return await _repository.ApproveQuoteAsync(quoteId, buyerCompanyId);
        }
        public async Task<dynamic> RejectQuoteAsync(long quoteId)
        {

            return await _repository.RejectQuoteAsync(quoteId);
        }
        public async Task<IEnumerable<SellerConfirmedOrderDto>> GetSellerConfirmedOrdersAsync(long sellerCompanyId)
        {
            return await _repository.GetSellerConfirmedOrdersAsync(sellerCompanyId);
        }
        public async Task<IEnumerable<SellerConfirmedOrderDto>> GetBuyerConfirmedOrdersAsync(long buyerCompanyId)
        {
            return await _repository.GetBuyerConfirmedOrdersAsync(buyerCompanyId);
        }

        public async Task<bool> UpdateOrderStatusTrackAsync(long orderId, string status)
        {
            var success = await _repository.UpdateOrderStatusTrackAsync(orderId, status);

            // If the status is updated to 'processing', manually release notifications to sellers
            if (success && string.Equals(status, "processing", System.StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var orderDetails = await _repository.GetOrderDetailsAsync(orderId);
                    if (orderDetails?.Order != null)
                    {
                        await SendFcmNotificationsForOrderAsync(orderId, orderDetails.Order.OrderNumber);
                    }
                }
                catch (System.Exception ex)
                {
                    System.Console.WriteLine($"Error sending notifications during manual release: {ex.Message}");
                }
            }

            if (success)
            {
                try
                {
                    var targets = (await _db.QueryAsync<(string OrderNumber, long UserId, long CompanyId, string? Email, string? FmcToken)>(@"
                        SELECT DISTINCT
                            COALESCE(co.purchase_order_number, o.order_number, CONCAT('ORD-', @OrderId)) AS OrderNumber,
                            u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                        FROM dbo.users u
                        LEFT JOIN dbo.confirmed_orders co ON (co.id = @OrderId OR co.rfq_order_id = @OrderId)
                        LEFT JOIN dbo.orders o ON o.id = COALESCE(co.rfq_order_id, @OrderId)
                        WHERE u.company_id IN (co.buyer_company_id, co.seller_company_id, o.buyer_company_id)",
                        new { OrderId = orderId })).ToList();

                    foreach (var t in targets)
                    {
                        var placeholders = new Dictionary<string, string>
                        {
                            { "#OrderNumber#", t.OrderNumber },
                            { "#OrderId#", orderId.ToString() },
                            { "#Status#", status }
                        };
                        if (!string.IsNullOrWhiteSpace(t.FmcToken))
                        {
                            long notifId = 0;
                            try
                            {
                                notifId = await _repository.InsertNotificationLogAsync(
                                    t.UserId, t.CompanyId, "order_track", t.FmcToken, "p");
                                await _fcmService.SendTemplateNotificationAsync(
                                    t.FmcToken,
                                    "PushOrderTrackTemplate",
                                    "Order Status Updated",
                                    $"Order #{t.OrderNumber} status updated to {status}.",
                                    placeholders,
                                    new Dictionary<string, string>
                                    {
                                        { "type", "order_track" },
                                        { "orderId", orderId.ToString() },
                                        { "orderNumber", t.OrderNumber },
                                        { "url", $"/management/orders/track/{orderId}" }
                                    });
                                await _repository.UpdateNotificationLogStatusAsync(notifId, "s");
                            }
                            catch
                            {
                                if (notifId > 0) try { await _repository.UpdateNotificationLogStatusAsync(notifId, "e"); } catch { }
                            }
                        }
                        if (!string.IsNullOrWhiteSpace(t.Email))
                        {
                            try
                            {
                                var html = await MailHelper.RenderEmailAsync(
                                    _staticValueRepo,
                                    "OrderTrackEmailTemplate",
                                    "Order Status Updated",
                                    @"<h3 style=""margin-top:0;color:#0f172a;"">Order Status Update</h3>
                                      <p>Your Order <strong>##OrderNumber#</strong> status has been updated to <strong>#Status#</strong>.</p>",
                                    placeholders);
                                await _emailService.SendAsync(t.Email, $"Order #{t.OrderNumber} - {status}", html);
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }

            return success;
        }

        public Task<(long RequestId, string Outcome)> CreateBuyerCustomRequestAsync(BuyerCustomRequestDto req)
            => _repository.CreateBuyerCustomRequestAsync(req);

        public Task<IEnumerable<BuyerCustomRequestViewDto>> GetSellerCustomRequestsAsync(long sellerCompanyId)
            => _repository.GetSellerCustomRequestsAsync(sellerCompanyId);

        public Task<string> ApproveBuyerCustomRequestAsync(long requestId, long sellerCompanyId, decimal? deliveryCharge = null, List<BuyerCustomRequestItemInput>? expectedItems = null)
            => _repository.ApproveBuyerCustomRequestAsync(requestId, sellerCompanyId, deliveryCharge, expectedItems);

        public Task<string> RejectBuyerCustomRequestAsync(long requestId, long sellerCompanyId, List<BuyerCustomRequestItemInput>? expectedItems = null)
            => _repository.RejectBuyerCustomRequestAsync(requestId, sellerCompanyId, expectedItems);

        public Task<IEnumerable<BuyerCustomRequestViewDto>> GetBuyerCustomRequestsForBuyerAsync(long buyerCompanyId)
            => _repository.GetBuyerCustomRequestsForBuyerAsync(buyerCompanyId);

        public Task<bool> BuyerApproveCustomRequestAsync(long requestId, long buyerCompanyId)
            => _repository.BuyerApproveCustomRequestAsync(requestId, buyerCompanyId);

        public Task<bool> BuyerRejectCustomRequestAsync(long requestId, long buyerCompanyId)
            => _repository.BuyerRejectCustomRequestAsync(requestId, buyerCompanyId);

        public Task<(int NewRequestsCount, int NewBidsCount, List<dynamic> RecentRequests, List<dynamic> RecentBids)> GetLoginActivitySummaryAsync(long companyId, string companyType, DateTimeOffset since)
            => _repository.GetLoginActivitySummaryAsync(companyId, companyType, since);

        public Task<IEnumerable<dynamic>> GetAdminTransactionsAsync()
            => _repository.GetAdminTransactionsAsync();

        public async Task<string?> ValidateCreditsAsync(long? sellerCompanyId, long? buyerCompanyId)
        {
            var (sellerReq, buyerReq) = await _repository.GetCreditRequirementsAsync();
            if (buyerCompanyId.HasValue && buyerCompanyId.Value > 0)
            {
                var buyerCredits = await _repository.GetCompanyCreditsAsync(buyerCompanyId.Value);
                if (buyerCredits < buyerReq)
                    return $"Insufficient buyer credits. At least {buyerReq} credit(s) required (current balance: {buyerCredits}).";
            }
            if (sellerCompanyId.HasValue && sellerCompanyId.Value > 0)
            {
                var sellerCredits = await _repository.GetCompanyCreditsAsync(sellerCompanyId.Value);
                if (sellerCredits < sellerReq)
                    return $"Insufficient seller credits. At least {sellerReq} credit(s) required (current balance: {sellerCredits}).";
            }
            return null;
        }

        public async Task<string?> ValidateQuoteApprovalCreditsAsync(long quoteId, long buyerCompanyId)
        {
            var sellerId = await _repository.GetQuoteSellerCompanyIdAsync(quoteId);
            return await ValidateCreditsAsync(sellerId, buyerCompanyId);
        }

        public async Task<string?> ValidateSellerCustomRequestCreditsAsync(long requestId, long sellerCompanyId)
        {
            var buyerId = await _repository.GetCustomRequestBuyerCompanyIdAsync(requestId);
            return await ValidateCreditsAsync(sellerCompanyId, buyerId);
        }

        public async Task<string?> ValidateBuyerCustomRequestCreditsAsync(long requestId, long buyerCompanyId)
        {
            var sellerId = await _repository.GetCustomRequestSellerCompanyIdAsync(requestId);
            return await ValidateCreditsAsync(sellerId, buyerCompanyId);
        }

    }
}
