using Dapper;
using Marketplace.Api.Services.Helper;
using Marketplace.Api.Services.Order;
using Marketplace.Model.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Data;
using Marketplace.Api.Filters;

namespace Marketplace.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class OrdersController : ControllerBase
    {
        private readonly IOrderService _orderService;
        public OrdersController(IOrderService orderService)
        {
            _orderService = orderService;
        }
        [HttpGet]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> Get([FromQuery] long? buyerId, [FromQuery] long? sellerId, [FromQuery] string? status = null)
        {
            try
            {
                var isSuperAdmin = User.HasClaim(c =>
                    c.Type == System.Security.Claims.ClaimTypes.Role &&
                    (c.Value.Equals("admin_ADMIN", StringComparison.OrdinalIgnoreCase) ||
                     c.Value.Equals("sadmin", StringComparison.OrdinalIgnoreCase) ||
                     c.Value.EndsWith("_ADMIN", StringComparison.OrdinalIgnoreCase)));

                if (!isSuperAdmin)
                {
                    buyerId = Convert.ToInt64(HttpContext.User.GetClaimValue("company_id"));
                }

                var orders = await _orderService.GetAllOrdersAsync(buyerId, sellerId, status);
                return Ok(orders);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error fetching orders.", details = ex.Message });
            }
        }
        [HttpGet("{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetWithDetails(long id)
        {
            try
            {

                var orderDetails = await _orderService.GetOrderByIdAsync(id);
                if (orderDetails.Order == null)
                    return NotFound();
                return Ok(orderDetails);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error fetching order details.", details = ex.Message });
            }
        }
        [HttpPost]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> Create([FromBody] OrderRequestDto request)
        {
            try
            {

                request.BuyerCompanyId = Convert.ToInt64(HttpContext.User.GetClaimValue("company_id"));
                var newOrderId = await _orderService.CreateOrderAsync(request);
                return CreatedAtAction(nameof(GetWithDetails), new { id = newOrderId }, new { message = "Order Created", orderId = newOrderId });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error creating order.", details = ex.Message });
            }
        }
        [HttpPut("{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> Update(long id, [FromBody] OrderRequestDto request)
        {
            try
            {
                var updatedId = await _orderService.UpdateOrderAsync(id, request);
                return Ok(new { message = "Order Updated", orderId = updatedId });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error updating order.", details = ex.Message });
            }
        }
        [HttpDelete("{id}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> Delete(long id)
        {
            try
            {
                var deletedId = await _orderService.DeleteOrderAsync(id);
                return Ok(new { message = "Order Deleted", orderId = deletedId });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error deleting order.", details = ex.Message });
            }
        }
        [HttpGet("seller-requests/{sellerCompanyId}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> GetSellerRequests(long sellerCompanyId)
        {
            try
            {
                var items = await _orderService.GetSellerRequestsAsync(sellerCompanyId);
                return Ok(new { success = true, data = items });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
        [HttpPost("submit-bulk-quote")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> SubmitBulkQuote([FromBody] SubmitBulkQuoteRequest req)
        {
            try
            {
                // Fail-safe check preventing empty UI selections from crashing the database
                if (req == null || req.Items == null || !req.Items.Any())
                    return BadRequest("Invalid bulk quote data. You must select at least one item.");

                await _orderService.SubmitBulkQuoteAsync(req);

                return Ok(new { success = true, message = "Bulk Quotation Sent Successfully!" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
        [HttpGet("sent-quotations/{sellerCompanyId}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> GetSentQuotations(long sellerCompanyId)
        {
            try
            {
                var items = await _orderService.GetSentQuotationsAsync(sellerCompanyId);
                return Ok(new { success = true, data = items });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
        [HttpGet("buyer-dashboard/{buyerCompanyId}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetBuyerDashboard(long buyerCompanyId)       
        
        {
            try
            {
                var dashboard = await _orderService.GetBuyerQuotationsAsync(buyerCompanyId);
                return Ok(new { success = true, data = dashboard });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
        [HttpPost("buyer-approve-quote/{quoteId}/{buyerCompanyId}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> ApproveQuote(long quoteId, long buyerCompanyId)
        {
            try
            {

                await _orderService.ApproveQuoteAsync(quoteId, buyerCompanyId);
                return Ok(new { success = true });
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }
        [HttpPost("buyer-reject-quote/{quoteId}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> RejectQuote(long quoteId)
        {
            try
            {
                await _orderService.RejectQuoteAsync(quoteId);
                return Ok(new { success = true });
            }
            catch (Exception ex) { return StatusCode(500, ex.Message); }
        }
        [HttpGet("seller-confirmed")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> GetSellerConfirmedOrders()
        {
            try
            {
                long sellerCompanyId = Convert.ToInt64(HttpContext.User.GetClaimValue("company_id"));
                var items = await _orderService.GetSellerConfirmedOrdersAsync(sellerCompanyId);

                // This cleanly wraps the array for your Angular `res.data`
                return Ok(new { success = true, data = items });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("buyer-confirmed/{buyerCompanyId}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> GetBuyerConfirmedOrders(long buyerCompanyId)
        {
            try
            {
                var items = await _orderService.GetBuyerConfirmedOrdersAsync(buyerCompanyId);
                return Ok(items);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("update-status/{orderId}/{status}")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> UpdateOrderStatus(long orderId, string status)
        {
            try
            {
                // Fail-safe check
                if (string.IsNullOrWhiteSpace(status))
                    return BadRequest(new { success = false, message = "Status cannot be empty" });

                // Executes the manual update
                await _orderService.UpdateOrderStatusTrackAsync(orderId, status);

                return Ok(new { success = true, message = "Order Status Updated" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("buyer-custom-request")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer,Retailer", Roles = "admin,editor")]
        public async Task<IActionResult> CreateBuyerCustomRequest([FromBody] BuyerCustomRequestDto req)
        {
            try
            {
                if (req == null || req.Items == null || !req.Items.Any())
                    return BadRequest(new { success = false, message = "At least one item is required." });

                var buyerClaim = HttpContext.User.GetClaimValue("company_id");
                if (long.TryParse(buyerClaim, out var cid) && cid > 0)
                    req.BuyerCompanyId = cid;

                var requestId = await _orderService.CreateBuyerCustomRequestAsync(req);
                return Ok(new { success = true, requestId, message = "Custom request sent to seller for approval." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("seller-custom-requests")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> GetSellerCustomRequests()
        {
            try
            {
                long sellerCompanyId = Convert.ToInt64(HttpContext.User.GetClaimValue("company_id"));
                var list = await _orderService.GetSellerCustomRequestsAsync(sellerCompanyId);
                return Ok(new { success = true, data = list });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        public class ApproveCustomRequestPayload
        {
            public decimal? DeliveryCharge { get; set; }
        }

        [HttpPost("seller-custom-request/{requestId}/approve")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> ApproveSellerCustomRequest(long requestId, [FromBody] ApproveCustomRequestPayload? payload = null)
        {
            try
            {
                long sellerCompanyId = Convert.ToInt64(HttpContext.User.GetClaimValue("company_id"));
                var ok = await _orderService.ApproveBuyerCustomRequestAsync(requestId, sellerCompanyId, payload?.DeliveryCharge);
                if (!ok) return NotFound(new { success = false, message = "Request not found." });
                return Ok(new { success = true, message = "Custom request approved and order confirmed." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("seller-custom-request/{requestId}/reject")]
        [AuthorizeRoles(CompanyTypes = "Manufacturer,Wholesaler,Distributor,Dealer", Roles = "admin,editor")]
        public async Task<IActionResult> RejectSellerCustomRequest(long requestId)
        {
            try
            {
                long sellerCompanyId = Convert.ToInt64(HttpContext.User.GetClaimValue("company_id"));
                var ok = await _orderService.RejectBuyerCustomRequestAsync(requestId, sellerCompanyId);
                if (!ok) return NotFound(new { success = false, message = "Request not found." });
                return Ok(new { success = true, message = "Custom request rejected." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("admin-transactions")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> GetAdminTransactions()
        {
            try
            {
                var result = await _orderService.GetAdminTransactionsAsync();
                return Ok(new { success = true, data = result });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

    }
}

