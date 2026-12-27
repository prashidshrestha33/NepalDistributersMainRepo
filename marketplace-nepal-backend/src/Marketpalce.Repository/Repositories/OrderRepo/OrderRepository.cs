using Dapper;
using Marketplace.Model.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.OrderRepo
{
    public class OrderRepository : IOrderRepository
    {
        private readonly IDbConnection _db;
        public OrderRepository(IDbConnection db)
        {
            _db = db;
        }
        public async Task<IEnumerable<OrderModel>> GetOrdersAsync(long? buyerCompanyId = null, long? sellerCompanyId = null, string? status = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var sql = @"
                SELECT
                    o.id AS Id,
                    o.order_number AS OrderNumber,
                    o.buyer_company_id AS BuyerCompanyId,
                    o.seller_company_id AS SellerCompanyId,
                    o.created_by AS CreatedBy,
                    o.status AS Status,
                    o.required_by_date AS RequiredByDate,
                    o.shipping_address AS ShippingAddress,
                    o.google_map_location AS GoogleMapLocation,
                    ISNULL(o.shipping_charge, 0) AS ShippingCharge,
                    ISNULL(o.vat_amount, 0) AS VatAmount,
                    ISNULL(o.grand_total, 0) AS GrandTotal,
                    o.remarks AS Remarks,
                    o.created_at AS CreatedAt,
                    o.updated_at AS UpdatedAt
                FROM dbo.orders o
                WHERE 1=1";

            if (buyerCompanyId.HasValue && buyerCompanyId.Value > 0)
                sql += " AND o.buyer_company_id = @BuyerCompanyId";
            if (sellerCompanyId.HasValue && sellerCompanyId.Value > 0)
                sql += " AND o.seller_company_id = @SellerCompanyId";
            if (!string.IsNullOrWhiteSpace(status))
                sql += " AND o.status = @Status";
            if (fromDate.HasValue)
                sql += " AND o.created_at >= @FromDate";
            if (toDate.HasValue)
                sql += " AND o.created_at <= @ToDate";

            sql += " ORDER BY o.created_at DESC;";

            return await _db.QueryAsync<OrderModel>(sql, new
            {
                BuyerCompanyId = buyerCompanyId,
                SellerCompanyId = sellerCompanyId,
                Status = status,
                FromDate = fromDate,
                ToDate = toDate
            });
        }
        public async Task<OrderDetailsDto> GetOrderDetailsAsync(long orderId)
        {
            const string orderSql = @"
                SELECT
                    o.id AS Id,
                    o.order_number AS OrderNumber,
                    o.buyer_company_id AS BuyerCompanyId,
                    o.seller_company_id AS SellerCompanyId,
                    o.created_by AS CreatedBy,
                    o.status AS Status,
                    o.required_by_date AS RequiredByDate,
                    o.shipping_address AS ShippingAddress,
                    o.google_map_location AS GoogleMapLocation,
                    ISNULL(o.shipping_charge, 0) AS ShippingCharge,
                    ISNULL(o.vat_amount, 0) AS VatAmount,
                    ISNULL(o.grand_total, 0) AS GrandTotal,
                    o.remarks AS Remarks,
                    o.created_at AS CreatedAt,
                    o.updated_at AS UpdatedAt
                FROM dbo.orders o
                WHERE o.id = @OrderId;";

            const string itemsSql = @"
                SELECT
                    oi.id AS Id,
                    oi.order_id AS OrderId,
                    oi.product_id AS ProductId,
                    COALESCE(p.name, 'Product #' + CAST(oi.product_id AS NVARCHAR(20))) AS ProductName,
                    oi.quantity AS Quantity,
                    COALESCE(p.unit, 'pcs') AS Unit,
                    ISNULL(oi.unit_rate, 0) AS UnitRate,
                    ISNULL(oi.total_amount, 0) AS TotalAmount,
                    oi.remarks AS Remarks
                FROM dbo.order_items oi
                LEFT JOIN dbo.products p ON p.id = oi.product_id
                WHERE oi.order_id = @OrderId
                ORDER BY oi.id ASC;";

            var order = await _db.QuerySingleOrDefaultAsync<OrderModel>(orderSql, new { OrderId = orderId });
            var items = (await _db.QueryAsync<OrderItemModel>(itemsSql, new { OrderId = orderId })).ToList();

            return new OrderDetailsDto
            {
                Order = order,
                Items = items
            };
        }
        public async Task<long> CreateOrderAsync(OrderRequestDto request)
        {
            try
            {
                var parameters = new DynamicParameters();
                parameters.Add("@Action", "CREATE");
                parameters.Add("@OrderNumber", request.OrderNumber);
                parameters.Add("@BuyerCompanyId", request.BuyerCompanyId);
                parameters.Add("@CreatedBy", request.CreatedBy);
                parameters.Add("@Status", request.Status);
                parameters.Add("@RequiredByDate", request.RequiredByDate);
                parameters.Add("@ShippingAddress", request.ShippingAddress);
                parameters.Add("@GoogleMapLocation", request.GoogleMapLocation);
                parameters.Add("@ShippingCharge", request.ShippingCharge);
                parameters.Add("@VatAmount", request.VatAmount);
                parameters.Add("@GrandTotal", request.GrandTotal);
                parameters.Add("@Remarks", request.Remarks);
                // Serialize Items list to JSON string so SQL OPENJSON can read it
                string? itemsJson = request.Items != null && request.Items.Any()
                    ? JsonSerializer.Serialize(request.Items)
                    : null;

                parameters.Add("@OrderItemsJSON", itemsJson);
                // The procedure returns the newly inserted ID
                return await _db.QuerySingleAsync<long>(
                    "dbo.sp_ManageOrderRecords",
                    parameters,
                    commandType: CommandType.StoredProcedure
                );
            }
            catch(Exception ex)
            {
                string ext = ex.Message;
                return 1;
            }
            
        }
        public async Task<long> UpdateOrderAsync(long orderId, OrderRequestDto request)
        {
            var parameters = new DynamicParameters();
            parameters.Add("@Action", "UPDATE");
            parameters.Add("@OrderId", orderId);
            parameters.Add("@BuyerCompanyId", request.BuyerCompanyId);
            parameters.Add("@SellerCompanyId", request.SellerCompanyId);
            parameters.Add("@Status", request.Status);
            parameters.Add("@RequiredByDate", request.RequiredByDate);
            parameters.Add("@ShippingAddress", request.ShippingAddress);
            parameters.Add("@GoogleMapLocation", request.GoogleMapLocation);
            parameters.Add("@ShippingCharge", request.ShippingCharge);
            parameters.Add("@VatAmount", request.VatAmount);
            parameters.Add("@GrandTotal", request.GrandTotal);
            parameters.Add("@Remarks", request.Remarks);
            string? itemsJson = request.Items != null && request.Items.Any()
                ? JsonSerializer.Serialize(request.Items)
                : null;

            parameters.Add("@OrderItemsJSON", itemsJson);
            // The procedure returns the updated ID
            return await _db.QuerySingleAsync<long>(
                "dbo.sp_ManageOrderRecords",
                parameters,
                commandType: CommandType.StoredProcedure
            );
        }
        public async Task<long> DeleteOrderAsync(long orderId)
        {
            var parameters = new DynamicParameters();
            parameters.Add("@Action", "DELETE");
            parameters.Add("@OrderId", orderId);
            return await _db.QuerySingleAsync<long>(
                "dbo.sp_ManageOrderRecords",
                parameters,
                commandType: CommandType.StoredProcedure
            );
        }
        public async Task<IEnumerable<QuotationRequestItemDto>> GetSellerRequestsAsync(long sellerCompanyId)
        {
            const string sql = @"
                WITH SellerMeta AS (
                    SELECT
                        c.id AS company_id,
                        LOWER(LTRIM(RTRIM(ISNULL(c.company_type, '')))) AS seller_type,
                        UPPER(LTRIM(RTRIM(ISNULL(c.order_flow_mode, 'H')))) AS flow_mode
                    FROM dbo.companies c
                    WHERE c.id = @SellerCompanyId
                ),
                AssignedCategories AS (
                    SELECT c.id
                    FROM dbo.Product_Categories c
                    INNER JOIN dbo.companies_category_assigned cca ON cca.category_id = c.id
                    WHERE cca.company_id = @SellerCompanyId
                    UNION ALL
                    SELECT child.id
                    FROM dbo.Product_Categories child
                    INNER JOIN AssignedCategories ac ON child.parent_id = ac.id
                ),
                RankedItems AS (
                    SELECT
                        oi.id                       AS OrderItemId,
                        o.id                        AS OrderId,
                        o.order_number              AS OrderNumber,
                        o.created_at                AS CreatedAt,
                        o.shipping_address          AS ShippingAddress,
                        o.google_map_location       AS GoogleMapLocation,
                        o.status                    AS Status,
                        p.name                      AS ProductName,
                        p.id                        AS ProductId,
                        (SELECT TOP 1 ImageName FROM dbo.ProductImages WHERE ProductId = p.id ORDER BY IsDefault DESC, id ASC) AS ProductImageUrl,
                        oi.quantity - COALESCE((
                            SELECT SUM(coi.confirmed_quantity)
                            FROM dbo.confirmed_orders co
                            INNER JOIN dbo.confirmed_order_items coi ON co.id = coi.confirmed_order_id
                            WHERE co.rfq_order_id = o.id
                              AND coi.product_id = oi.product_id
                              AND co.status <> 'cancelled'
                        ), 0)                       AS RemainingQuantity,
                        p.unit                      AS Unit,
                        ROW_NUMBER() OVER (
                            PARTITION BY oi.id, o.id
                            ORDER BY o.created_at DESC
                        ) AS rn
                    FROM dbo.orders o
                    INNER JOIN dbo.companies bc     ON bc.id = o.buyer_company_id
                    CROSS JOIN SellerMeta sm
                    INNER JOIN dbo.order_items oi   ON oi.order_id = o.id
                    INNER JOIN dbo.products p       ON p.id = oi.product_id
                    INNER JOIN AssignedCategories ac ON ac.id = p.category_id
                    WHERE o.status NOT IN ('cancelled', 'delivered', 'completed')
                      AND o.buyer_company_id <> @SellerCompanyId
                      AND (p.approve_fg = 1 OR LOWER(ISNULL(p.status, '')) = 'approved')
                      AND (
                          (sm.flow_mode = 'H' AND (
                              (sm.seller_type = 'wholesaler' AND LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) = 'retailer')
                              OR (sm.seller_type IN ('distributor', 'distributer', 'dealer') AND LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) = 'wholesaler')
                              OR (sm.seller_type = 'manufacturer' AND LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) IN ('distributor', 'distributer', 'dealer'))
                          ))
                          OR
                          (sm.flow_mode = 'C' AND EXISTS (
                              SELECT 1 FROM dbo.company_order_access coa
                              WHERE coa.company_id = @SellerCompanyId
                                AND LOWER(LTRIM(RTRIM(coa.access_company_type))) = LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, ''))))
                          ))
                      )
                      AND NOT EXISTS (
                          SELECT 1
                          FROM dbo.quotes q
                          INNER JOIN dbo.quote_items qi ON q.id = qi.quote_id
                          WHERE q.order_id = o.id
                            AND q.quoted_by = @SellerCompanyId
                            AND qi.product_id = oi.product_id
                            AND LOWER(ISNULL(q.status, 'pending')) NOT IN ('approved', 'rejected')
                      )
                )
                SELECT
                    OrderItemId,
                    OrderId,
                    OrderNumber,
                    CreatedAt,
                    ShippingAddress,
                    GoogleMapLocation,
                    Status,
                    ProductName,
                    ProductId,
                    ProductImageUrl,
                    RemainingQuantity AS RequestedQuantity,
                    Unit
                FROM RankedItems
                WHERE rn = 1
                  AND RemainingQuantity > 0
                ORDER BY CreatedAt DESC;";

            return await _db.QueryAsync<QuotationRequestItemDto>(sql, new { SellerCompanyId = sellerCompanyId });
        }
        public async Task<long> SubmitQuoteAsync(SubmitQuoteRequest req)
        {
            var p = new DynamicParameters();
            p.Add("@OrderId", req.OrderId);
            p.Add("@OrderItemId", req.OrderItemId);
            p.Add("@QuotedBy", req.QuotedBy);
            p.Add("@ProductId", req.ProductId);
            p.Add("@Quantity", req.Quantity);
            p.Add("@UnitRate", req.UnitRate);
            p.Add("@DeliveryCharge", req.DeliveryCharge);
            p.Add("@Notes", req.Notes);
            // Execute SP and grab the NewQuoteId returned via SCOPE_IDENTITY
            return await _db.QuerySingleAsync<long>(
                "dbo.sp_SubmitQuotation",
                p,
                commandType: CommandType.StoredProcedure);
        }
        public async Task<bool> SubmitBulkQuoteAsync(SubmitBulkQuoteRequest req)
        {
            var p = new DynamicParameters();
            p.Add("@QuotedBy", req.QuotedBy);
            p.Add("@DeliveryCharge", req.DeliveryCharge);
            p.Add("@ItemsJSON", System.Text.Json.JsonSerializer.Serialize(req.Items));
            String AS = System.Text.Json.JsonSerializer.Serialize(req.Items);
            // Safely handles null text inputs
            p.Add("@Notes", req.Notes ?? "");

            // Serializes the complex array securely into a flat string for SQL
            p.Add("@ItemsJSON", System.Text.Json.JsonSerializer.Serialize(req.Items));

            // Execute the Bulk insertion script!
            await _db.ExecuteAsync("dbo.sp_SubmitBulkQuotation", p, commandType: CommandType.StoredProcedure);

            return true;
        }
        public async Task<IEnumerable<SentQuotationDto>> GetSentQuotationsAsync(long sellerCompanyId)
        {
            const string sql = @"
                SELECT
                    q.id AS QuoteId,
                    q.quote_number AS QuoteNumber,
                    q.order_id AS OrderId,
                    ISNULL(o.order_number, CONCAT('ORD-', q.order_id)) AS OrderNumber,
                    ISNULL(o.shipping_address, 'Store Pickup') AS ShippingAddress,
                    COALESCE(p.name, pLegacy.name, 'Product') AS ProductName,
                    COALESCE(pi.ImageName, piLegacy.ImageName) AS ProductImageUrl,
                    COALESCE(qi.quantity, q.quantity, 0) AS QuotedQuantity,
                    COALESCE(qi.unit_rate, q.unit_rate, 0) AS UnitRate,
                    ISNULL(q.shipping_charge, ISNULL(q.delevery_charge, 0)) AS DeliveryCharge,
                    COALESCE(qi.total_amount, q.total_amount, 0) AS TotalAmount,
                    qi.notes AS ItemNote,
                    CASE
                        WHEN LOWER(ISNULL(q.status, 'open')) = 'open'
                             AND (
                                 EXISTS (
                                     SELECT 1 FROM dbo.quotes q2
                                     WHERE q2.order_id = q.order_id
                                       AND q2.quoted_by <> @SellerCompanyId
                                       AND LOWER(ISNULL(q2.status, '')) = 'approved'
                                 )
                                 OR EXISTS (
                                     SELECT 1 FROM dbo.confirmed_orders co
                                     WHERE co.rfq_order_id = q.order_id
                                       AND co.seller_company_id <> @SellerCompanyId
                                       AND LOWER(ISNULL(co.status, '')) <> 'cancelled'
                                 )
                             )
                        THEN 'other_approved'
                        ELSE LOWER(ISNULL(q.status, 'open'))
                    END AS Status,
                    q.created_at AS CreatedAt
                FROM dbo.quotes q
                INNER JOIN dbo.orders o ON q.order_id = o.id
                LEFT JOIN dbo.quote_items qi ON qi.quote_id = q.id
                LEFT JOIN dbo.products p ON qi.product_id = p.id
                LEFT JOIN dbo.ProductImages pi ON p.id = pi.ProductId AND pi.IsDefault = 1
                LEFT JOIN dbo.products pLegacy ON q.product_id = pLegacy.id
                LEFT JOIN dbo.ProductImages piLegacy ON pLegacy.id = piLegacy.ProductId AND piLegacy.IsDefault = 1
                WHERE q.quoted_by = @SellerCompanyId
                ORDER BY q.created_at DESC, q.id DESC;";

            return await _db.QueryAsync<SentQuotationDto>(sql, new { SellerCompanyId = sellerCompanyId });
        }
        public async Task<BuyerQuotationDashboardDto> GetBuyerQuotationsAsync(long buyerCompanyId)
        {
            using var multi = await _db.QueryMultipleAsync(
                "dbo.sp_GetBuyerQuotations",
                new { BuyerCompanyId = buyerCompanyId },
                commandType: CommandType.StoredProcedure);

            var dashboard = new BuyerQuotationDashboardDto();

            // Grabs ResultSet 1 (Anonymous 24HR Inbox sorted by Best Price)
            var inbox = (await multi.ReadAsync<SentQuotationDto>()).ToList();

            // Grabs ResultSet 2 (History)
            dashboard.History = (await multi.ReadAsync<SentQuotationDto>()).ToList();

            // Exclude products/orders that already have an approved bid/item
            var approvedPairs = (await _db.QueryAsync<(long OrderId, long ProductId)>(
                @"SELECT DISTINCT
                    CAST(co.rfq_order_id AS BIGINT) AS OrderId,
                    CAST(coi.product_id AS BIGINT) AS ProductId
                  FROM dbo.confirmed_orders co
                  INNER JOIN dbo.confirmed_order_items coi ON co.id = coi.confirmed_order_id
                  WHERE co.buyer_company_id = @BuyerCompanyId
                    AND co.rfq_order_id IS NOT NULL
                    AND coi.product_id IS NOT NULL",
                new { BuyerCompanyId = buyerCompanyId })).ToHashSet();

            foreach (var h in dashboard.History)
            {
                if (string.Equals(h.QuoteStatus, "approved", StringComparison.OrdinalIgnoreCase)
                    && h.OrderId.HasValue && h.ProductId.HasValue)
                {
                    approvedPairs.Add((h.OrderId.Value, h.ProductId.Value));
                }
            }

            if (approvedPairs.Count > 0)
            {
                inbox = inbox
                    .Where(row => !(row.OrderId.HasValue && row.ProductId.HasValue
                        && approvedPairs.Contains((row.OrderId.Value, row.ProductId.Value))))
                    .ToList();
            }

            dashboard.Inbox = inbox;
            return dashboard;
        }
        public async Task<dynamic> ApproveQuoteAsync(long quoteId, long buyerCompanyId)
        {
            var quoteMeta = await _db.QueryFirstOrDefaultAsync<QuoteHeaderRow>(
                "SELECT CAST(id AS BIGINT) AS Id, CAST(order_id AS BIGINT) AS OrderId, CAST(quoted_by AS BIGINT) AS QuotedBy, CAST(ISNULL(shipping_charge, 0) AS DECIMAL(18,2)) AS DeliveryCharge FROM dbo.quotes WHERE id = @QuoteId",
                new { QuoteId = quoteId });

            int existingConfirmedCount = 0;
            if (quoteMeta != null && quoteMeta.OrderId > 0)
            {
                existingConfirmedCount = await _db.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM dbo.confirmed_orders WHERE rfq_order_id = @OrderId",
                    new { OrderId = quoteMeta.OrderId });
            }

            var p = new DynamicParameters();
            p.Add("@QuoteId", quoteId);
            p.Add("@BuyerCompanyId", buyerCompanyId);

            var res = await _db.ExecuteAsync("dbo.sp_ApproveQuotation", p, commandType: CommandType.StoredProcedure);

            if (quoteMeta != null)
            {
                await DeductOrderCreditsAsync(quoteMeta.OrderId, buyerCompanyId, quoteMeta.QuotedBy, existingConfirmedCount == 0);
            }

            return res;
        }

        private async Task DeductOrderCreditsAsync(long orderId, long buyerCompanyId, long sellerCompanyId, bool isFirstConfirmedForOrder)
        {
            try
            {
                var creditConfigs = (await _db.QueryAsync<(string StaticValueKey, string StaticDesc)>(
                    "SELECT ISNULL(static_value, '') AS StaticValueKey, ISNULL(Static_desc, '') AS StaticDesc FROM dbo.static_value WHERE Catalog_id = 6")).ToList();

                int sellerCredit = 1;
                int buyerCredit = 1;
                bool useMultiCredit = true;

                foreach (var cfg in creditConfigs)
                {
                    var desc = cfg.StaticDesc.Trim().ToLowerInvariant();
                    if (desc.Contains("credit per order seller") || desc.Contains("cradit per order seller"))
                    {
                        if (int.TryParse(cfg.StaticValueKey, out var sc)) sellerCredit = sc;
                    }
                    else if (desc.Contains("credit per order buyer") || desc.Contains("cradit per order buyer"))
                    {
                        if (int.TryParse(cfg.StaticValueKey, out var bc)) buyerCredit = bc;
                    }
                    else if (desc.Contains("use multi credit"))
                    {
                        useMultiCredit = cfg.StaticValueKey.Trim().Equals("y", StringComparison.OrdinalIgnoreCase);
                    }
                }

                if (sellerCredit > 0 && sellerCompanyId > 0)
                {
                    var sellerBalance = await _db.QuerySingleOrDefaultAsync<int?>(
                        "UPDATE dbo.companies SET credits = CASE WHEN ISNULL(credits, 0) >= @Amt THEN ISNULL(credits, 0) - @Amt ELSE 0 END OUTPUT INSERTED.credits WHERE id = @CompanyId",
                        new { Amt = sellerCredit, CompanyId = sellerCompanyId });
                    await _db.ExecuteAsync(@"
                        INSERT INTO dbo.company_credit_history (company_id, change_amount, balance_after, activity, reference_id, created_at, created_by)
                        VALUES (@CompanyId, @ChangeAmount, @BalanceAfter, @Activity, @ReferenceId, SYSUTCDATETIME(), 'system');",
                        new
                        {
                            CompanyId = sellerCompanyId,
                            ChangeAmount = -sellerCredit,
                            BalanceAfter = sellerBalance,
                            Activity = $"Order #{orderId} Confirmed (Seller)",
                            ReferenceId = orderId
                        });
                }

                if (buyerCredit > 0 && buyerCompanyId > 0 && (useMultiCredit || isFirstConfirmedForOrder))
                {
                    var buyerBalance = await _db.QuerySingleOrDefaultAsync<int?>(
                        "UPDATE dbo.companies SET credits = CASE WHEN ISNULL(credits, 0) >= @Amt THEN ISNULL(credits, 0) - @Amt ELSE 0 END OUTPUT INSERTED.credits WHERE id = @CompanyId",
                        new { Amt = buyerCredit, CompanyId = buyerCompanyId });
                    await _db.ExecuteAsync(@"
                        INSERT INTO dbo.company_credit_history (company_id, change_amount, balance_after, activity, reference_id, created_at, created_by)
                        VALUES (@CompanyId, @ChangeAmount, @BalanceAfter, @Activity, @ReferenceId, SYSUTCDATETIME(), 'system');",
                        new
                        {
                            CompanyId = buyerCompanyId,
                            ChangeAmount = -buyerCredit,
                            BalanceAfter = buyerBalance,
                            Activity = $"Order #{orderId} Confirmed (Buyer)",
                            ReferenceId = orderId
                        });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Credit deduction warning: {ex.Message}");
            }
        }
        public async Task<dynamic> RejectQuoteAsync(long quoteId)
        {
                return await _db.ExecuteAsync("dbo.sp_RejectQuotation", new { QuoteId = quoteId }, commandType: CommandType.StoredProcedure);
        }
        public async Task<IEnumerable<SellerConfirmedOrderDto>> GetSellerConfirmedOrdersAsync(long sellerCompanyId)
        {
            var lookup = new Dictionary<long, SellerConfirmedOrderDto>();

            await _db.QueryAsync<SellerConfirmedOrderDto, SellerConfirmedOrderItemDto, SellerConfirmedOrderDto>(
                "dbo.sp_GetSellerConfirmedOrders",
                (order, item) =>
                {
                    // If this Master Order is not yet in our dictionary, add it!
                    if (!lookup.TryGetValue(order.OrderId, out var currentOrder))
                    {
                        currentOrder = order;
                        currentOrder.Items = new List<SellerConfirmedOrderItemDto>();
                        lookup.Add(currentOrder.OrderId, currentOrder);
                    }

                    // Append the child item cleanly
                    if (item != null && item.ItemId > 0)
                    {
                        currentOrder.Items.Add(item);
                    }

                    return currentOrder;
                },
                new { SellerCompanyId = sellerCompanyId },
                splitOn: "ItemId", // 👈 Crucial! This is where the SQL columns split from Master to Child Item
                commandType: CommandType.StoredProcedure
            );

            return lookup.Values;
        }
        public async Task<IEnumerable<SellerConfirmedOrderDto>> GetBuyerConfirmedOrdersAsync(long buyerCompanyId)
        {
            var lookup = new Dictionary<long, SellerConfirmedOrderDto>();

            await _db.QueryAsync<SellerConfirmedOrderDto, SellerConfirmedOrderItemDto, SellerConfirmedOrderDto>(
                "dbo.sp_GetBuyerConfirmedOrders",
                (order, item) =>
                {
                    if (!lookup.TryGetValue(order.OrderId, out var currentOrder))
                    {
                        currentOrder = order;
                        currentOrder.Items = new List<SellerConfirmedOrderItemDto>();
                        lookup.Add(currentOrder.OrderId, currentOrder);
                    }

                    if (item != null && item.ItemId > 0)
                    {
                        currentOrder.Items.Add(item);
                    }

                    return currentOrder;
                },
                new { BuyerCompanyId = buyerCompanyId },
                splitOn: "ItemId",
                commandType: CommandType.StoredProcedure
            );

            return lookup.Values;
        }

        public async Task<bool> UpdateOrderStatusTrackAsync(long orderId, string status)
        {
            var p = new DynamicParameters();
            p.Add("@OrderId", orderId);

            // Safely trims or decodes the status string just in case
            p.Add("@NewStatus", status?.Trim() ?? "");

            await _db.ExecuteAsync("dbo.sp_UpdateOrderStatus", p, commandType: CommandType.StoredProcedure);
            return true;
        }

        public async Task<IEnumerable<FcmRecipientDto>> GetFcmRecipientsForOrderCategoriesAsync(long orderId)
        {
            const string sql = @"
                WITH OrderMeta AS (
                    SELECT
                        o.id AS order_id,
                        o.buyer_company_id,
                        LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) AS buyer_type
                    FROM dbo.orders o
                    INNER JOIN dbo.companies bc ON bc.id = o.buyer_company_id
                    WHERE o.id = @OrderId
                ),
                OrderCategoryAncestors AS (
                    SELECT c.id, c.parent_id
                    FROM dbo.Product_Categories c
                    INNER JOIN dbo.products p ON p.category_id = c.id
                    INNER JOIN dbo.order_items oi ON p.id = oi.product_id
                    WHERE oi.order_id = @OrderId
                      AND (p.approve_fg = 1 OR LOWER(ISNULL(p.status, '')) = 'approved')
                    UNION ALL
                    SELECT parent.id, parent.parent_id
                    FROM dbo.Product_Categories parent
                    INNER JOIN OrderCategoryAncestors oca ON parent.id = oca.parent_id
                )
                SELECT DISTINCT u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                FROM dbo.users u
                INNER JOIN dbo.companies sc ON sc.id = u.company_id
                CROSS JOIN OrderMeta om
                JOIN dbo.companies_category_assigned a ON u.company_id = a.company_id
                JOIN OrderCategoryAncestors oca ON a.category_id = oca.id
                WHERE u.company_id <> om.buyer_company_id
                  AND a.push_notificaion = 'y'
                  AND ((u.fmc_token IS NOT NULL AND u.fmc_token <> '') OR (u.email IS NOT NULL AND u.email <> ''))
                  AND (
                      (UPPER(LTRIM(RTRIM(ISNULL(sc.order_flow_mode, 'H')))) = 'H' AND (
                          (LOWER(LTRIM(RTRIM(ISNULL(sc.company_type, '')))) = 'wholesaler' AND om.buyer_type = 'retailer')
                          OR (LOWER(LTRIM(RTRIM(ISNULL(sc.company_type, '')))) IN ('distributor', 'distributer', 'dealer') AND om.buyer_type = 'wholesaler')
                          OR (LOWER(LTRIM(RTRIM(ISNULL(sc.company_type, '')))) = 'manufacturer' AND om.buyer_type IN ('distributor', 'distributer', 'dealer'))
                      ))
                      OR
                      (UPPER(LTRIM(RTRIM(ISNULL(sc.order_flow_mode, 'H')))) = 'C' AND EXISTS (
                          SELECT 1 FROM dbo.company_order_access coa
                          WHERE coa.company_id = sc.id
                            AND LOWER(LTRIM(RTRIM(coa.access_company_type))) = om.buyer_type
                      ))
                  )";
            
            return await _db.QueryAsync<FcmRecipientDto>(sql, new { OrderId = orderId });
        }

        public async Task<long> InsertNotificationLogAsync(long userId, long? companyId, string type, string payload, string isRead)
        {
            const string sql = @"
                INSERT INTO dbo.notifications (user_id, company_id, type, payload, is_read, created_at, otp_token)
                OUTPUT INSERTED.id
                VALUES (@UserId, @CompanyId, @Type, @Payload, @IsRead, SYSUTCDATETIME(), NULL)";
            
            return await _db.QuerySingleAsync<long>(sql, new { UserId = userId, CompanyId = companyId, Type = type, Payload = payload, IsRead = isRead });
        }

        public async Task UpdateNotificationLogStatusAsync(long notificationId, string isRead)
        {
            const string sql = @"
                UPDATE dbo.notifications 
                SET is_read = @IsRead 
                WHERE id = @NotificationId";
            
            await _db.ExecuteAsync(sql, new { NotificationId = notificationId, IsRead = isRead });
        }

        public async Task ClearStaleFcmTokenAsync(string fcmToken)
        {
            if (string.IsNullOrWhiteSpace(fcmToken)) return;
            await _db.ExecuteAsync(
                "UPDATE dbo.users SET fmc_token = NULL WHERE fmc_token = @Token",
                new { Token = fcmToken });
        }

        private async Task EnsureCustomRequestsTablesAsync()
        {
            const string ddl = @"
                IF OBJECT_ID('dbo.buyer_custom_requests', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.buyer_custom_requests (
                        id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        quote_id BIGINT NOT NULL,
                        order_id BIGINT NOT NULL,
                        buyer_company_id BIGINT NOT NULL,
                        seller_company_id BIGINT NOT NULL,
                        delivery_charge DECIMAL(18,2) NOT NULL DEFAULT 0,
                        notes NVARCHAR(MAX) NULL,
                        status NVARCHAR(50) NOT NULL DEFAULT 'pending_seller_approval',
                        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME(),
                        updated_at DATETIMEOFFSET NULL
                    );
                END
                IF COL_LENGTH('dbo.buyer_custom_requests', 'updated_at') IS NULL
                BEGIN
                    ALTER TABLE dbo.buyer_custom_requests ADD updated_at DATETIMEOFFSET NULL;
                END
                IF OBJECT_ID('dbo.buyer_custom_request_items', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.buyer_custom_request_items (
                        id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        request_id BIGINT NOT NULL,
                        product_id BIGINT NOT NULL,
                        product_name NVARCHAR(255) NOT NULL,
                        requested_quantity DECIMAL(18,2) NOT NULL,
                        unit_rate DECIMAL(18,2) NOT NULL,
                        line_total DECIMAL(18,2) NOT NULL
                    );
                END";
            await _db.ExecuteAsync(ddl);
        }

        private class QuoteHeaderRow
        {
            public long Id { get; set; }
            public long OrderId { get; set; }
            public long QuotedBy { get; set; }
            public decimal DeliveryCharge { get; set; }
        }

        public async Task<(long RequestId, string Outcome)> CreateBuyerCustomRequestAsync(BuyerCustomRequestDto req)
        {
            await EnsureCustomRequestsTablesAsync();

            var quoteInfo = await _db.QueryFirstOrDefaultAsync<QuoteHeaderRow>(
                @"SELECT
                    CAST(id AS BIGINT) AS Id,
                    CAST(order_id AS BIGINT) AS OrderId,
                    CAST(quoted_by AS BIGINT) AS QuotedBy,
                    CAST(ISNULL(shipping_charge, 0) AS DECIMAL(18,2)) AS DeliveryCharge
                  FROM dbo.quotes WHERE id = @QuoteId",
                new { req.QuoteId });

            if (quoteInfo == null)
                throw new Exception("Quote not found.");

            long sellerCompanyId = quoteInfo.QuotedBy;
            long orderId = req.OrderId > 0 ? req.OrderId : quoteInfo.OrderId;
            decimal deliveryCharge = quoteInfo.DeliveryCharge;

            const string insertItem = @"
                INSERT INTO dbo.buyer_custom_request_items
                    (request_id, product_id, product_name, requested_quantity, unit_rate, line_total)
                VALUES
                    (@RequestId, @ProductId, @ProductName, @Quantity, @UnitRate, @LineTotal);";

            // Check if there is already a pending_seller_approval request for this quote/order/buyer
            var existingReq = await _db.QueryFirstOrDefaultAsync<dynamic>(@"
                SELECT TOP 1 id, notes
                FROM dbo.buyer_custom_requests
                WHERE quote_id = @QuoteId
                  AND order_id = @OrderId
                  AND buyer_company_id = @BuyerCompanyId
                  AND status = 'pending_seller_approval'
                ORDER BY id DESC;",
                new { req.QuoteId, OrderId = orderId, req.BuyerCompanyId });

            if (existingReq != null)
            {
                long existingId = Convert.ToInt64(existingReq.id);
                var existingItems = (await _db.QueryAsync<BuyerCustomRequestItemViewDto>(@"
                    SELECT product_id AS ProductId, requested_quantity AS RequestedQuantity, unit_rate AS UnitRate
                    FROM dbo.buyer_custom_request_items
                    WHERE request_id = @RequestId",
                    new { RequestId = existingId })).ToList();

                var existingSig = string.Join("|", existingItems
                    .OrderBy(x => x.ProductId)
                    .Select(x => $"{x.ProductId}:{x.RequestedQuantity:0.###}:{x.UnitRate:0.##}"));
                var incomingSig = string.Join("|", req.Items
                    .OrderBy(x => x.ProductId)
                    .Select(x => $"{x.ProductId}:{x.Quantity:0.###}:{x.UnitRate:0.##}"));

                string existingNotes = (string)(existingReq.notes ?? "") ?? "";
                string incomingNotes = req.Notes ?? "";

                if (existingSig == incomingSig && string.Equals(existingNotes.Trim(), incomingNotes.Trim(), StringComparison.Ordinal))
                {
                    return (existingId, "unchanged");
                }

                // Update existing pending request before seller acts
                await _db.ExecuteAsync(
                    "UPDATE dbo.buyer_custom_requests SET notes = @Notes, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                    new { Notes = req.Notes, Id = existingId });

                await _db.ExecuteAsync(
                    "DELETE FROM dbo.buyer_custom_request_items WHERE request_id = @RequestId",
                    new { RequestId = existingId });

                foreach (var item in req.Items)
                {
                    var name = item.ProductName ?? await _db.ExecuteScalarAsync<string>("SELECT name FROM dbo.products WHERE id = @Id", new { Id = item.ProductId }) ?? $"Product #{item.ProductId}";
                    await _db.ExecuteAsync(insertItem, new
                    {
                        RequestId = existingId,
                        item.ProductId,
                        ProductName = name,
                        item.Quantity,
                        item.UnitRate,
                        LineTotal = item.Quantity * item.UnitRate
                    });
                }

                return (existingId, "updated");
            }

            const string insertHeader = @"
                INSERT INTO dbo.buyer_custom_requests
                    (quote_id, order_id, buyer_company_id, seller_company_id, delivery_charge, notes, status, updated_at)
                OUTPUT INSERTED.id
                VALUES
                    (@QuoteId, @OrderId, @BuyerCompanyId, @SellerCompanyId, @DeliveryCharge, @Notes, 'pending_seller_approval', SYSUTCDATETIME());";

            var requestId = await _db.QuerySingleAsync<long>(insertHeader, new
            {
                req.QuoteId,
                OrderId = orderId,
                req.BuyerCompanyId,
                SellerCompanyId = sellerCompanyId,
                DeliveryCharge = deliveryCharge,
                req.Notes
            });

            foreach (var item in req.Items)
            {
                var name = item.ProductName ?? await _db.ExecuteScalarAsync<string>("SELECT name FROM dbo.products WHERE id = @Id", new { Id = item.ProductId }) ?? $"Product #{item.ProductId}";
                await _db.ExecuteAsync(insertItem, new
                {
                    RequestId = requestId,
                    item.ProductId,
                    ProductName = name,
                    item.Quantity,
                    item.UnitRate,
                    LineTotal = item.Quantity * item.UnitRate
                });
            }

            return (requestId, "created");
        }

        public async Task<IEnumerable<BuyerCustomRequestViewDto>> GetSellerCustomRequestsAsync(long sellerCompanyId)
        {
            await EnsureCustomRequestsTablesAsync();

            const string sql = @"
                SELECT
                    r.id AS RequestId,
                    r.quote_id AS QuoteId,
                    q.quote_number AS QuoteNumber,
                    r.order_id AS OrderId,
                    o.order_number AS OrderNumber,
                    r.buyer_company_id AS BuyerCompanyId,
                    c.name AS BuyerCompanyName,
                    r.seller_company_id AS SellerCompanyId,
                    r.status AS Status,
                    r.delivery_charge AS DeliveryCharge,
                    r.notes AS Notes,
                    r.created_at AS CreatedAt,
                    i.id AS Id,
                    i.request_id AS RequestId,
                    i.product_id AS ProductId,
                    i.product_name AS ProductName,
                    i.requested_quantity AS RequestedQuantity,
                    i.unit_rate AS UnitRate,
                    i.line_total AS LineTotal
                FROM dbo.buyer_custom_requests r
                LEFT JOIN dbo.quotes q ON q.id = r.quote_id
                LEFT JOIN dbo.orders o ON o.id = r.order_id
                LEFT JOIN dbo.Companies c ON c.id = r.buyer_company_id
                LEFT JOIN dbo.buyer_custom_request_items i ON i.request_id = r.id
                WHERE r.seller_company_id = @SellerCompanyId
                ORDER BY r.created_at DESC, i.id ASC;";

            var lookup = new Dictionary<long, BuyerCustomRequestViewDto>();
            await _db.QueryAsync<BuyerCustomRequestViewDto, BuyerCustomRequestItemViewDto, BuyerCustomRequestViewDto>(
                sql,
                (req, item) =>
                {
                    if (!lookup.TryGetValue(req.RequestId, out var existing))
                    {
                        existing = req;
                        existing.Items = new List<BuyerCustomRequestItemViewDto>();
                        lookup.Add(existing.RequestId, existing);
                    }
                    if (item != null && item.Id > 0)
                    {
                        existing.Items.Add(item);
                    }
                    return existing;
                },
                new { SellerCompanyId = sellerCompanyId },
                splitOn: "Id"
            );

            return lookup.Values;
        }

        private async Task<bool> IsSellerRequestSnapshotStaleAsync(long requestId, dynamic req, List<BuyerCustomRequestItemInput>? expectedItems)
        {
            if (!string.Equals((string)(req.status ?? ""), "pending_seller_approval", StringComparison.OrdinalIgnoreCase))
                return true;

            if (expectedItems == null || expectedItems.Count == 0)
                return false;

            var liveItems = (await _db.QueryAsync<BuyerCustomRequestItemViewDto>(@"
                SELECT product_id AS ProductId, requested_quantity AS RequestedQuantity, unit_rate AS UnitRate
                FROM dbo.buyer_custom_request_items
                WHERE request_id = @RequestId",
                new { RequestId = requestId })).ToList();

            var liveSig = string.Join("|", liveItems
                .OrderBy(x => x.ProductId)
                .Select(x => $"{x.ProductId}:{x.RequestedQuantity:0.###}:{x.UnitRate:0.##}"));
            var expectedSig = string.Join("|", expectedItems
                .OrderBy(x => x.ProductId)
                .Select(x => $"{x.ProductId}:{x.Quantity:0.###}:{x.UnitRate:0.##}"));

            return liveSig != expectedSig;
        }

        public async Task<string> ApproveBuyerCustomRequestAsync(long requestId, long sellerCompanyId, decimal? updatedDeliveryCharge = null, List<BuyerCustomRequestItemInput>? expectedItems = null)
        {
            await EnsureCustomRequestsTablesAsync();

            var req = await _db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT * FROM dbo.buyer_custom_requests WHERE id = @RequestId AND seller_company_id = @SellerCompanyId",
                new { RequestId = requestId, SellerCompanyId = sellerCompanyId });

            if (req == null) return string.Empty;

            if (await IsSellerRequestSnapshotStaleAsync(requestId, req, expectedItems))
                return "stale";

            decimal originalDelivery = req.delivery_charge != null ? Convert.ToDecimal(req.delivery_charge) : 0m;
            if (updatedDeliveryCharge.HasValue && updatedDeliveryCharge.Value != originalDelivery)
            {
                await _db.ExecuteAsync(
                    "UPDATE dbo.buyer_custom_requests SET delivery_charge = @DeliveryCharge, status = 'pending_buyer_approval', updated_at = SYSUTCDATETIME() WHERE id = @RequestId",
                    new { RequestId = requestId, DeliveryCharge = updatedDeliveryCharge.Value });
                return "pending_buyer_approval";
            }

            await ConfirmCustomRequestOrderAsync(req, updatedDeliveryCharge ?? originalDelivery);
            return "approved";
        }

        private async Task ConfirmCustomRequestOrderAsync(dynamic req, decimal deliveryCharge)
        {
            long requestId = Convert.ToInt64(req.id);
            long sellerCompanyId = Convert.ToInt64(req.seller_company_id);
            long orderId = Convert.ToInt64(req.order_id);
            long quoteId = Convert.ToInt64(req.quote_id);
            long buyerCompanyId = Convert.ToInt64(req.buyer_company_id);

            var items = (await _db.QueryAsync<BuyerCustomRequestItemViewDto>(
                @"SELECT id AS Id, request_id AS RequestId, product_id AS ProductId, product_name AS ProductName,
                         requested_quantity AS RequestedQuantity, unit_rate AS UnitRate, line_total AS LineTotal
                  FROM dbo.buyer_custom_request_items WHERE request_id = @RequestId",
                new { RequestId = requestId })).ToList();

            decimal subTotal = items.Sum(x => x.LineTotal);
            decimal grandTotal = subTotal + deliveryCharge;

            int existingConfirmedCount = await _db.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.confirmed_orders WHERE rfq_order_id = @OrderId",
                new { OrderId = orderId });

            var poNumber = "PO-" + Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant();
            var shipAddr = await _db.ExecuteScalarAsync<string>("SELECT shipping_address FROM dbo.orders WHERE id = @OrderId", new { OrderId = orderId }) ?? "";

            const string insertConfirmedOrder = @"
                INSERT INTO dbo.confirmed_orders
                    (purchase_order_number, buyer_company_id, seller_company_id, rfq_order_id, grand_total_amount, shipping_address, status, created_at)
                OUTPUT INSERTED.id
                VALUES
                    (@PoNumber, @BuyerCompanyId, @SellerCompanyId, @OrderId, @GrandTotal, @ShipAddr, 'Inprogress', SYSDATETIMEOFFSET());";

            var confirmedOrderId = await _db.QuerySingleAsync<long>(insertConfirmedOrder, new
            {
                PoNumber = poNumber,
                BuyerCompanyId = buyerCompanyId,
                SellerCompanyId = sellerCompanyId,
                OrderId = orderId,
                GrandTotal = grandTotal,
                ShipAddr = shipAddr
            });

            const string insertConfirmedItem = @"
                INSERT INTO dbo.confirmed_order_items
                    (confirmed_order_id, quote_id, original_order_item_id, product_id, confirmed_quantity, unit_rate, delivery_charge, total_item_price)
                VALUES
                    (@ConfirmedOrderId, @QuoteId, @OriginalOrderItemId, @ProductId, @Quantity, @UnitRate, @DeliveryCharge, @LineTotal);";

            bool isFirst = true;
            foreach (var item in items)
            {
                var origOrderItemId = await _db.ExecuteScalarAsync<long?>(
                    "SELECT TOP 1 id FROM dbo.order_items WHERE order_id = @OrderId AND product_id = @ProductId",
                    new { OrderId = orderId, item.ProductId }) ?? 0;

                await _db.ExecuteAsync(insertConfirmedItem, new
                {
                    ConfirmedOrderId = confirmedOrderId,
                    QuoteId = quoteId,
                    OriginalOrderItemId = origOrderItemId,
                    item.ProductId,
                    Quantity = item.RequestedQuantity,
                    item.UnitRate,
                    DeliveryCharge = isFirst ? deliveryCharge : 0m,
                    item.LineTotal
                });
                isFirst = false;
            }

            await _db.ExecuteAsync(
                "UPDATE dbo.buyer_custom_requests SET status = 'approved', delivery_charge = @DeliveryCharge WHERE id = @RequestId",
                new { RequestId = requestId, DeliveryCharge = deliveryCharge });

            await DeductOrderCreditsAsync(orderId, buyerCompanyId, sellerCompanyId, existingConfirmedCount == 0);
        }

        public async Task<IEnumerable<BuyerCustomRequestViewDto>> GetBuyerCustomRequestsForBuyerAsync(long buyerCompanyId)
        {
            await EnsureCustomRequestsTablesAsync();

            const string sql = @"
                SELECT
                    r.id AS RequestId, r.quote_id AS QuoteId, q.quote_number AS QuoteNumber,
                    r.order_id AS OrderId, ISNULL(o.order_number, CONCAT('ORD-', r.order_id)) AS OrderNumber,
                    r.buyer_company_id AS BuyerCompanyId, bc.name AS BuyerCompanyName,
                    r.seller_company_id AS SellerCompanyId, sc.name AS SellerCompanyName,
                    r.status AS Status, r.delivery_charge AS DeliveryCharge,
                    r.notes AS Notes, r.created_at AS CreatedAt, COALESCE(r.updated_at, r.created_at) AS UpdatedAt,
                    i.id AS Id, i.request_id AS RequestId, i.product_id AS ProductId, i.product_name AS ProductName,
                    i.requested_quantity AS RequestedQuantity, i.unit_rate AS UnitRate, i.line_total AS LineTotal
                FROM dbo.buyer_custom_requests r
                INNER JOIN dbo.buyer_custom_request_items i ON r.id = i.request_id
                LEFT JOIN dbo.quotes q ON q.id = r.quote_id
                LEFT JOIN dbo.orders o ON o.id = r.order_id
                LEFT JOIN dbo.companies bc ON bc.id = r.buyer_company_id
                LEFT JOIN dbo.companies sc ON sc.id = r.seller_company_id
                WHERE r.buyer_company_id = @BuyerCompanyId
                ORDER BY r.created_at DESC, i.id ASC;";

            var lookup = new Dictionary<long, BuyerCustomRequestViewDto>();
            await _db.QueryAsync<BuyerCustomRequestViewDto, BuyerCustomRequestItemViewDto, BuyerCustomRequestViewDto>(
                sql,
                (req, item) =>
                {
                    if (!lookup.TryGetValue(req.RequestId, out var existing))
                    {
                        existing = req;
                        existing.Items = new List<BuyerCustomRequestItemViewDto>();
                        lookup.Add(existing.RequestId, existing);
                    }
                    if (item != null && item.Id > 0)
                    {
                        existing.Items.Add(item);
                    }
                    return existing;
                },
                new { BuyerCompanyId = buyerCompanyId },
                splitOn: "Id"
            );

            return lookup.Values;
        }

        public async Task<bool> BuyerApproveCustomRequestAsync(long requestId, long buyerCompanyId)
        {
            await EnsureCustomRequestsTablesAsync();

            var req = await _db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT * FROM dbo.buyer_custom_requests WHERE id = @RequestId AND buyer_company_id = @BuyerCompanyId AND status = 'pending_buyer_approval'",
                new { RequestId = requestId, BuyerCompanyId = buyerCompanyId });

            if (req == null) return false;

            decimal deliveryCharge = req.delivery_charge != null ? Convert.ToDecimal(req.delivery_charge) : 0m;
            await ConfirmCustomRequestOrderAsync(req, deliveryCharge);
            return true;
        }

        public async Task<bool> BuyerRejectCustomRequestAsync(long requestId, long buyerCompanyId)
        {
            await EnsureCustomRequestsTablesAsync();

            var rows = await _db.ExecuteAsync(
                "UPDATE dbo.buyer_custom_requests SET status = 'rejected' WHERE id = @RequestId AND buyer_company_id = @BuyerCompanyId AND status = 'pending_buyer_approval'",
                new { RequestId = requestId, BuyerCompanyId = buyerCompanyId });

            return rows > 0;
        }

        public async Task<(int NewRequestsCount, int NewBidsCount, List<dynamic> RecentRequests, List<dynamic> RecentBids)> GetLoginActivitySummaryAsync(long companyId, string companyType, DateTimeOffset since)
        {
            var recentBids = (await _db.QueryAsync<dynamic>(@"
                SELECT DISTINCT TOP 5
                    q.id AS quoteId,
                    q.quote_number AS quoteNumber,
                    o.id AS orderId,
                    ISNULL(o.order_number, CONCAT('ORD-', o.id)) AS orderNumber,
                    q.created_at AS createdAt
                FROM dbo.quotes q
                INNER JOIN dbo.orders o ON o.id = q.order_id
                WHERE o.buyer_company_id = @CompanyId
                  AND q.status = 'open'
                  AND q.created_at >= @Since
                ORDER BY q.created_at DESC",
                new { CompanyId = companyId, Since = since })).ToList();

            int newBidsCount = await _db.ExecuteScalarAsync<int>(@"
                SELECT COUNT(DISTINCT q.id)
                FROM dbo.quotes q
                INNER JOIN dbo.orders o ON o.id = q.order_id
                WHERE o.buyer_company_id = @CompanyId
                  AND q.status = 'open'
                  AND q.created_at >= @Since",
                new { CompanyId = companyId, Since = since });

            var sellerRequests = (await GetSellerRequestsAsync(companyId)).ToList();
            var groupedRequests = sellerRequests
                .Where(r => r.OrderId > 0)
                .GroupBy(r => r.OrderId)
                .Select(g => new
                {
                    orderId = g.Key,
                    orderNumber = $"ORD-{g.Key}",
                    productSummary = string.Join(", ", g.Select(x => x.ProductName).Distinct().Take(2)),
                    itemCount = g.Count()
                })
                .Cast<dynamic>()
                .Take(5)
                .ToList();

            int newRequestsCount = sellerRequests
                .Where(r => r.OrderId > 0)
                .Select(r => r.OrderId)
                .Distinct()
                .Count();

            return (newRequestsCount, newBidsCount, groupedRequests, recentBids);
        }

        public async Task<string> RejectBuyerCustomRequestAsync(long requestId, long sellerCompanyId, List<BuyerCustomRequestItemInput>? expectedItems = null)
        {
            await EnsureCustomRequestsTablesAsync();

            var req = await _db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT * FROM dbo.buyer_custom_requests WHERE id = @RequestId AND seller_company_id = @SellerCompanyId",
                new { RequestId = requestId, SellerCompanyId = sellerCompanyId });

            if (req == null) return string.Empty;

            if (await IsSellerRequestSnapshotStaleAsync(requestId, req, expectedItems))
                return "stale";

            var rows = await _db.ExecuteAsync(
                "UPDATE dbo.buyer_custom_requests SET status = 'rejected', updated_at = SYSUTCDATETIME() WHERE id = @RequestId AND seller_company_id = @SellerCompanyId",
                new { RequestId = requestId, SellerCompanyId = sellerCompanyId });

            return rows > 0 ? "rejected" : string.Empty;
        }

        public async Task<IEnumerable<dynamic>> GetAdminTransactionsAsync()
        {
            const string sql = @"
                SELECT
                    o.id AS OrderId,
                    o.order_number AS OrderNumber,
                    o.status AS OrderStatus,
                    o.created_at AS OrderCreatedAt,
                    o.shipping_address AS ShippingAddress,
                    bc.name AS BuyerCompanyName,
                    q.id AS QuoteId,
                    q.quote_number AS QuoteNumber,
                    q.status AS QuoteStatus,
                    ISNULL(q.shipping_charge, 0) AS DeliveryCharge,
                    q.created_at AS QuoteCreatedAt,
                    sc.name AS SellerCompanyName,
                    (SELECT COUNT(*) FROM dbo.quote_items qi WHERE qi.quote_id = q.id) AS ItemsCount,
                    (SELECT ISNULL(SUM(qi.quantity * qi.unit_rate), 0) FROM dbo.quote_items qi WHERE qi.quote_id = q.id) + ISNULL(q.shipping_charge, 0) AS QuoteTotalAmount
                FROM dbo.orders o
                LEFT JOIN dbo.Companies bc ON bc.id = o.buyer_company_id
                LEFT JOIN dbo.quotes q ON q.order_id = o.id
                LEFT JOIN dbo.Companies sc ON sc.id = q.quoted_by
                ORDER BY o.created_at DESC, q.created_at DESC;";

            return await _db.QueryAsync<dynamic>(sql);
        }

    }
}
