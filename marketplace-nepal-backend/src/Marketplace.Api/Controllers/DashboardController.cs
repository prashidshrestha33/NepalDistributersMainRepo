using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Marketplace.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly IDbConnection _db;
        private static bool _visitsTableChecked = false;

        public DashboardController(IDbConnection db)
        {
            _db = db;
        }

        private async Task EnsureSiteVisitsTableAsync()
        {
            if (_visitsTableChecked) return;
            try
            {
                const string ddl = @"
                    IF OBJECT_ID('dbo.site_visits', 'U') IS NULL
                    BEGIN
                        CREATE TABLE dbo.site_visits (
                            id BIGINT IDENTITY(1,1) PRIMARY KEY,
                            page_path NVARCHAR(255) NULL,
                            visitor_ip NVARCHAR(100) NULL,
                            user_id BIGINT NULL,
                            visited_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME()
                        );
                    END";
                await _db.ExecuteAsync(ddl);
                _visitsTableChecked = true;
            }
            catch
            {
                // Ignore if permissions prevent DDL
            }
        }

        public class TrackVisitDto
        {
            public string? PagePath { get; set; }
        }

        [HttpPost("track-visit")]
        [AllowAnonymous]
        public async Task<IActionResult> TrackVisit([FromBody] TrackVisitDto? body)
        {
            await EnsureSiteVisitsTableAsync();
            try
            {
                var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
                long? userId = null;
                var uidClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("userId")?.Value;
                if (long.TryParse(uidClaim, out var parsedUid)) userId = parsedUid;

                await _db.ExecuteAsync(
                    @"INSERT INTO dbo.site_visits (page_path, visitor_ip, user_id) VALUES (@PagePath, @Ip, @UserId)",
                    new { PagePath = body?.PagePath ?? "/", Ip = ip, UserId = userId });
            }
            catch
            {
                // Non-fatal
            }
            return Ok(new { success = true });
        }

        [HttpGet("summary")]
        [Authorize]
        public async Task<IActionResult> GetSummary()
        {
            await EnsureSiteVisitsTableAsync();

            var roles = User.Claims
                .Where(c => c.Type == ClaimTypes.Role)
                .Select(c => (c.Value ?? "").Trim().ToLowerInvariant())
                .ToList();

            var companyTypeClaim = User.Claims
                .FirstOrDefault(c => c.Type.Equals("company_type", StringComparison.OrdinalIgnoreCase)
                                  || c.Type.Equals("companyType", StringComparison.OrdinalIgnoreCase))?.Value ?? "";

            long companyId = 0;
            var cidClaim = User.Claims
                .FirstOrDefault(c => c.Type.Equals("company_id", StringComparison.OrdinalIgnoreCase)
                                  || c.Type.Equals("companyId", StringComparison.OrdinalIgnoreCase))?.Value;
            long.TryParse(cidClaim, out companyId);

            bool isSuperAdmin = roles.Contains("sadmin") || companyTypeClaim.Equals("ADMIN", StringComparison.OrdinalIgnoreCase);

            // Build last 12 months skeleton (oldest -> newest)
            var now = DateTime.UtcNow;
            var months = Enumerable.Range(0, 12)
                .Select(i => now.AddMonths(-11 + i))
                .Select(d => new { Year = d.Year, Month = d.Month, Label = d.ToString("MMM") })
                .ToList();

            if (isSuperAdmin)
            {
                const string adminCountsSql = @"
                    SELECT
                        (SELECT COUNT(*) FROM dbo.orders) AS TotalTransactions,
                        (SELECT COUNT(*) FROM dbo.orders WHERE LOWER(ISNULL(status, 'pending')) IN ('pending', 'processing', 'open')) AS PendingTransactions,
                        (SELECT COUNT(*) FROM dbo.orders WHERE CAST(created_at AS DATE) = CAST(SYSUTCDATETIME() AS DATE)) AS TodaysPurchaseRequests,
                        (SELECT COUNT(*) FROM dbo.orders WHERE LOWER(ISNULL(status, 'pending')) = 'pending') AS NewRequestsCount,
                        (SELECT COUNT(*) FROM dbo.products WHERE ISNULL(ActiveFlag, 1) = 1) AS TotalProducts,
                        (SELECT COUNT(*) FROM dbo.companies) AS TotalCompanies,
                        (SELECT COUNT(*) FROM dbo.companies WHERE UPPER(LTRIM(RTRIM(ISNULL(approve_fg, '')))) = 'S') AS TotalSuspendedCompanies,
                        (SELECT COUNT(*) FROM dbo.companies WHERE LOWER(LTRIM(RTRIM(ISNULL(company_type, '')))) = 'retailer') AS TotalRetailers,
                        (SELECT COUNT(*) FROM dbo.companies WHERE LOWER(LTRIM(RTRIM(ISNULL(company_type, '')))) = 'wholesaler') AS TotalWholesalers,
                        (SELECT COUNT(*) FROM dbo.companies WHERE LOWER(LTRIM(RTRIM(ISNULL(company_type, '')))) = 'manufacturer') AS TotalManufacturers,
                        (SELECT COUNT(*) FROM dbo.companies WHERE LOWER(LTRIM(RTRIM(ISNULL(company_type, '')))) IN ('dealer', 'diller', 'distributor', 'distributer')) AS TotalDealers,
                        (SELECT COUNT(*) FROM dbo.quotes) AS QuotesSent,
                        (SELECT COUNT(*) FROM dbo.confirmed_orders) AS DealsClosed,
                        (SELECT COUNT(*) FROM dbo.site_visits) AS TotalSiteVisits,
                        (SELECT COUNT(*) FROM dbo.site_visits WHERE CAST(visited_at AS DATE) = CAST(SYSUTCDATETIME() AS DATE)) AS TodaySiteVisits;";

                var counts = await _db.QueryFirstOrDefaultAsync<dynamic>(adminCountsSql);

                int pendingCreditRequests = 0;
                int totalCreditRequests = 0;
                try
                {
                    pendingCreditRequests = await _db.ExecuteScalarAsync<int>(
                        "IF OBJECT_ID('dbo.credit_request', 'U') IS NOT NULL SELECT COUNT(*) FROM dbo.credit_request WHERE LOWER(ISNULL(status, 'pending')) = 'pending' ELSE SELECT 0");
                    totalCreditRequests = await _db.ExecuteScalarAsync<int>(
                        "IF OBJECT_ID('dbo.credit_request', 'U') IS NOT NULL SELECT COUNT(*) FROM dbo.credit_request ELSE SELECT 0");
                }
                catch { }

                var monthlyRaw = (await _db.QueryAsync<(int Yr, int Mo, decimal Total)>(@"
                    SELECT YEAR(created_at) AS Yr, MONTH(created_at) AS Mo, SUM(ISNULL(grand_total_amount, 0)) AS Total
                    FROM dbo.confirmed_orders
                    WHERE created_at >= DATEADD(MONTH, -11, DATEFROMPARTS(YEAR(SYSUTCDATETIME()), MONTH(SYSUTCDATETIME()), 1))
                    GROUP BY YEAR(created_at), MONTH(created_at)")).ToList();

                var monthlySeries = months.Select(m => new
                {
                    label = m.Label,
                    amount = monthlyRaw.FirstOrDefault(r => r.Yr == m.Year && r.Mo == m.Month).Total
                }).ToList();

                var recentOrders = (await _db.QueryAsync<dynamic>(@"
                    SELECT TOP 8
                        o.id AS id,
                        ISNULL(o.order_number, CONCAT('ORD-', o.id)) AS orderNumber,
                        ISNULL(c.name, 'Unknown Company') AS customer,
                        ISNULL(o.status, 'Pending') AS status,
                        o.created_at AS date,
                        ISNULL((
                            SELECT TOP 1 p.name
                            FROM dbo.order_items oi
                            INNER JOIN dbo.products p ON p.id = oi.product_id
                            WHERE oi.order_id = o.id
                            ORDER BY oi.id ASC
                        ), 'Order Items') AS product,
                        ISNULL((SELECT COUNT(*) FROM dbo.order_items oi WHERE oi.order_id = o.id), 0) AS itemCount,
                        COALESCE(
                            (SELECT TOP 1 co.grand_total_amount FROM dbo.confirmed_orders co WHERE co.rfq_order_id = o.id ORDER BY co.id DESC),
                            (SELECT TOP 1 q.total_amount FROM dbo.quotes q WHERE q.order_id = o.id ORDER BY q.id DESC),
                            0
                        ) AS amount
                    FROM dbo.orders o
                    LEFT JOIN dbo.companies c ON c.id = o.buyer_company_id
                    ORDER BY o.created_at DESC, o.id DESC")).ToList();

                return Ok(new
                {
                    isSuperAdmin = true,
                    stats = new
                    {
                        totalTransactions = (int)(counts?.TotalTransactions ?? 0),
                        pendingTransactions = (int)(counts?.PendingTransactions ?? 0),
                        totalSiteVisits = (int)(counts?.TotalSiteVisits ?? 0),
                        todaySiteVisits = (int)(counts?.TodaySiteVisits ?? 0),
                        todaysPurchaseRequests = (int)(counts?.TodaysPurchaseRequests ?? 0),
                        newRequestsCount = (int)(counts?.NewRequestsCount ?? 0),
                        pendingCreditRequests,
                        totalCreditRequests,
                        totalProducts = (int)(counts?.TotalProducts ?? 0),
                        totalCompanies = (int)(counts?.TotalCompanies ?? 0),
                        totalSuspendedCompanies = (int)(counts?.TotalSuspendedCompanies ?? 0),
                        totalRetailers = (int)(counts?.TotalRetailers ?? 0),
                        totalWholesalers = (int)(counts?.TotalWholesalers ?? 0),
                        totalManufacturers = (int)(counts?.TotalManufacturers ?? 0),
                        totalDealers = (int)(counts?.TotalDealers ?? 0),
                        totalSuccessfulTransactions = (int)(counts?.DealsClosed ?? 0),
                        quotesSent = (int)(counts?.QuotesSent ?? 0),
                        dealsClosed = (int)(counts?.DealsClosed ?? 0)
                    },
                    monthlySeries,
                    recentOrders,
                    latestCategoryRequests = Array.Empty<object>()
                });
            }

            // NON-SUPER ADMIN: only this company's data + latest requests in their assigned categories
            const string companyCountsSql = @"
                SELECT
                    (SELECT COUNT(*) FROM dbo.orders o
                     WHERE o.buyer_company_id = @CompanyId
                        OR EXISTS (SELECT 1 FROM dbo.quotes q WHERE q.order_id = o.id AND q.quoted_by = @CompanyId)) AS TotalOrders,
                    (SELECT COUNT(*) FROM dbo.confirmed_orders
                     WHERE buyer_company_id = @CompanyId OR seller_company_id = @CompanyId) AS TotalDeals,
                    (SELECT COUNT(*) FROM dbo.products WHERE company_id = @CompanyId AND ISNULL(ActiveFlag, 1) = 1) AS TotalProducts,
                    ISNULL((SELECT TOP 1 credits FROM dbo.companies WHERE id = @CompanyId), 0) AS CreditPoints,
                    (SELECT COUNT(*) FROM dbo.quotes q
                     INNER JOIN dbo.orders o ON o.id = q.order_id
                     WHERE q.quoted_by = @CompanyId OR o.buyer_company_id = @CompanyId) AS QuotesSent,
                    (SELECT COUNT(*) FROM dbo.confirmed_orders
                     WHERE buyer_company_id = @CompanyId OR seller_company_id = @CompanyId) AS DealsClosed;";

            var cCounts = await _db.QueryFirstOrDefaultAsync<dynamic>(companyCountsSql, new { CompanyId = companyId });

            var cMonthlyRaw = (await _db.QueryAsync<(int Yr, int Mo, decimal Total)>(@"
                SELECT YEAR(created_at) AS Yr, MONTH(created_at) AS Mo, SUM(ISNULL(grand_total_amount, 0)) AS Total
                FROM dbo.confirmed_orders
                WHERE (buyer_company_id = @CompanyId OR seller_company_id = @CompanyId)
                  AND created_at >= DATEADD(MONTH, -11, DATEFROMPARTS(YEAR(SYSUTCDATETIME()), MONTH(SYSUTCDATETIME()), 1))
                GROUP BY YEAR(created_at), MONTH(created_at)", new { CompanyId = companyId })).ToList();

            var cMonthlySeries = months.Select(m => new
            {
                label = m.Label,
                amount = cMonthlyRaw.FirstOrDefault(r => r.Yr == m.Year && r.Mo == m.Month).Total
            }).ToList();

            var cRecentOrders = (await _db.QueryAsync<dynamic>(@"
                SELECT TOP 8
                    o.id AS id,
                    ISNULL(o.order_number, CONCAT('ORD-', o.id)) AS orderNumber,
                    ISNULL(bc.name, 'Company') AS customer,
                    ISNULL(o.status, 'Pending') AS status,
                    o.created_at AS date,
                    ISNULL((
                        SELECT TOP 1 p.name
                        FROM dbo.order_items oi
                        INNER JOIN dbo.products p ON p.id = oi.product_id
                        WHERE oi.order_id = o.id
                        ORDER BY oi.id ASC
                    ), 'Order Items') AS product,
                    ISNULL((SELECT COUNT(*) FROM dbo.order_items oi WHERE oi.order_id = o.id), 0) AS itemCount,
                    COALESCE(
                        (SELECT TOP 1 co.grand_total_amount FROM dbo.confirmed_orders co WHERE co.rfq_order_id = o.id AND (co.buyer_company_id = @CompanyId OR co.seller_company_id = @CompanyId) ORDER BY co.id DESC),
                        (SELECT TOP 1 q.total_amount FROM dbo.quotes q WHERE q.order_id = o.id AND q.quoted_by = @CompanyId ORDER BY q.id DESC),
                        0
                    ) AS amount
                FROM dbo.orders o
                LEFT JOIN dbo.companies bc ON bc.id = o.buyer_company_id
                WHERE o.buyer_company_id = @CompanyId
                   OR EXISTS (SELECT 1 FROM dbo.quotes q WHERE q.order_id = o.id AND q.quoted_by = @CompanyId)
                ORDER BY o.created_at DESC, o.id DESC", new { CompanyId = companyId })).ToList();

            // Latest requests matching this company's assigned categories (and hierarchy/override for sellers)
            var latestCategoryRequests = (await _db.QueryAsync<dynamic>(@"
                WITH CompanyMeta AS (
                    SELECT TOP 1
                        LOWER(LTRIM(RTRIM(ISNULL(company_type, '')))) AS company_type,
                        UPPER(LTRIM(RTRIM(ISNULL(order_flow_mode, 'H')))) AS flow_mode
                    FROM dbo.companies
                    WHERE id = @CompanyId
                ),
                AssignedCategories AS (
                    SELECT c.id
                    FROM dbo.Product_Categories c
                    INNER JOIN dbo.companies_category_assigned cc ON cc.category_id = c.id
                    WHERE cc.company_id = @CompanyId
                    UNION ALL
                    SELECT child.id
                    FROM dbo.Product_Categories child
                    INNER JOIN AssignedCategories parent ON child.parent_id = parent.id
                )
                SELECT DISTINCT TOP 8
                    o.id AS orderId,
                    ISNULL(o.order_number, CONCAT('ORD-', o.id)) AS orderNumber,
                    ISNULL(bc.name, 'Buyer') AS buyerCompanyName,
                    ISNULL(bc.company_type, '') AS buyerType,
                    ISNULL(o.status, 'pending') AS status,
                    o.created_at AS createdAt,
                    p.name AS productName,
                    pc.name AS categoryName,
                    oi.quantity AS quantity,
                    ISNULL(oi.unit, p.unit) AS unit
                FROM dbo.orders o
                INNER JOIN dbo.companies bc ON bc.id = o.buyer_company_id
                INNER JOIN dbo.order_items oi ON oi.order_id = o.id
                INNER JOIN dbo.products p ON p.id = oi.product_id
                INNER JOIN dbo.Product_Categories pc ON pc.id = p.category_id
                INNER JOIN AssignedCategories ac ON ac.id = p.category_id
                CROSS JOIN CompanyMeta cm
                WHERE o.status NOT IN ('cancelled', 'delivered')
                  AND (p.approve_fg = 1 OR LOWER(ISNULL(p.status, '')) = 'approved')
                  AND (
                      (cm.company_type = 'retailer' AND o.buyer_company_id = @CompanyId)
                      OR (
                          cm.company_type <> 'retailer'
                          AND o.buyer_company_id <> @CompanyId
                          AND (
                              (cm.flow_mode = 'H' AND (
                                  (cm.company_type = 'wholesaler' AND LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) = 'retailer')
                                  OR (cm.company_type IN ('distributor', 'distributer', 'dealer') AND LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) = 'wholesaler')
                                  OR (cm.company_type = 'manufacturer' AND LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) IN ('distributor', 'distributer', 'dealer'))
                              ))
                              OR (cm.flow_mode = 'C' AND EXISTS (
                                  SELECT 1 FROM dbo.company_order_access coa
                                  WHERE coa.company_id = @CompanyId
                                    AND LOWER(LTRIM(RTRIM(coa.access_company_type))) = LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, ''))))
                              ))
                          )
                      )
                  )
                ORDER BY o.created_at DESC, o.id DESC;", new { CompanyId = companyId })).ToList();

            return Ok(new
            {
                isSuperAdmin = false,
                stats = new
                {
                    totalOrders = (int)(cCounts?.TotalOrders ?? 0),
                    totalDeals = (int)(cCounts?.TotalDeals ?? 0),
                    totalProducts = (int)(cCounts?.TotalProducts ?? 0),
                    creditPoints = Convert.ToDecimal(cCounts?.CreditPoints ?? 0),
                    quotesSent = (int)(cCounts?.QuotesSent ?? 0),
                    dealsClosed = (int)(cCounts?.DealsClosed ?? 0)
                },
                monthlySeries = cMonthlySeries,
                recentOrders = cRecentOrders,
                latestCategoryRequests
            });
        }
    }
}
