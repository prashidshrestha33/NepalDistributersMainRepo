using Dapper;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.DashboardRepo
{
    public class DashboardRepository : IDashboardRepository
    {
        private readonly IDbConnection _db;

        public DashboardRepository(IDbConnection db)
        {
            _db = db;
        }

        public Task TrackVisitAsync(string pagePath, string? ip, long? userId)
        {
            return _db.ExecuteAsync(
                @"INSERT INTO dbo.site_visits (page_path, visitor_ip, user_id) VALUES (@PagePath, @Ip, @UserId)",
                new { PagePath = pagePath, Ip = ip, UserId = userId });
        }

        public Task<dynamic?> GetAdminCountsAsync()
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
                    (SELECT COUNT(*) FROM dbo.companies WHERE LOWER(LTRIM(RTRIM(ISNULL(company_type, '')))) IN ('distributor', 'distributer')) AS TotalDealers,
                    (SELECT COUNT(*) FROM dbo.quotes) AS QuotesSent,
                    (SELECT COUNT(*) FROM dbo.confirmed_orders) AS DealsClosed,
                    (SELECT COUNT(*) FROM dbo.site_visits) AS TotalSiteVisits,
                    (SELECT COUNT(*) FROM dbo.site_visits WHERE CAST(visited_at AS DATE) = CAST(SYSUTCDATETIME() AS DATE)) AS TodaySiteVisits;";
            return _db.QueryFirstOrDefaultAsync<dynamic>(adminCountsSql);
        }

        public async Task<(int PendingCreditRequests, int TotalCreditRequests)> GetCreditRequestCountsAsync()
        {
            try
            {
                var pending = await _db.ExecuteScalarAsync<int>(
                    "IF OBJECT_ID('dbo.credit_request', 'U') IS NOT NULL SELECT COUNT(*) FROM dbo.credit_request WHERE LOWER(ISNULL(status, 'pending')) = 'pending' ELSE SELECT 0");
                var total = await _db.ExecuteScalarAsync<int>(
                    "IF OBJECT_ID('dbo.credit_request', 'U') IS NOT NULL SELECT COUNT(*) FROM dbo.credit_request ELSE SELECT 0");
                return (pending, total);
            }
            catch
            {
                return (0, 0);
            }
        }

        public async Task<List<(int Yr, int Mo, decimal Total)>> GetAdminMonthlySalesAsync()
        {
            var rows = await _db.QueryAsync<(int Yr, int Mo, decimal Total)>(@"
                SELECT YEAR(created_at) AS Yr, MONTH(created_at) AS Mo, SUM(ISNULL(grand_total_amount, 0)) AS Total
                FROM dbo.confirmed_orders
                WHERE created_at >= DATEADD(MONTH, -11, DATEFROMPARTS(YEAR(SYSUTCDATETIME()), MONTH(SYSUTCDATETIME()), 1))
                GROUP BY YEAR(created_at), MONTH(created_at)");
            return rows.ToList();
        }

        public async Task<List<dynamic>> GetAdminRecentOrdersAsync()
        {
            var rows = await _db.QueryAsync<dynamic>(@"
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
                ORDER BY o.created_at DESC, o.id DESC");
            return rows.ToList();
        }

        public Task<dynamic?> GetCompanyCountsAsync(long companyId)
        {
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
            return _db.QueryFirstOrDefaultAsync<dynamic>(companyCountsSql, new { CompanyId = companyId });
        }

        public async Task<List<(int Yr, int Mo, decimal Total)>> GetCompanyMonthlySalesAsync(long companyId)
        {
            var rows = await _db.QueryAsync<(int Yr, int Mo, decimal Total)>(@"
                SELECT YEAR(created_at) AS Yr, MONTH(created_at) AS Mo, SUM(ISNULL(grand_total_amount, 0)) AS Total
                FROM dbo.confirmed_orders
                WHERE (buyer_company_id = @CompanyId OR seller_company_id = @CompanyId)
                  AND created_at >= DATEADD(MONTH, -11, DATEFROMPARTS(YEAR(SYSUTCDATETIME()), MONTH(SYSUTCDATETIME()), 1))
                GROUP BY YEAR(created_at), MONTH(created_at)", new { CompanyId = companyId });
            return rows.ToList();
        }

        public async Task<List<dynamic>> GetCompanyRecentOrdersAsync(long companyId)
        {
            var rows = await _db.QueryAsync<dynamic>(@"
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
                ORDER BY o.created_at DESC, o.id DESC", new { CompanyId = companyId });
            return rows.ToList();
        }

        public async Task<List<dynamic>> GetLatestCategoryRequestsAsync(long companyId)
        {
            var rows = await _db.QueryAsync<dynamic>(@"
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
                                  OR (cm.company_type IN ('distributor', 'distributer') AND LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) = 'wholesaler')
                                  OR (cm.company_type = 'manufacturer' AND LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, '')))) IN ('distributor', 'distributer'))
                              ))
                              OR (cm.flow_mode = 'C' AND EXISTS (
                                  SELECT 1 FROM dbo.company_order_access coa
                                  WHERE coa.company_id = @CompanyId
                                    AND LOWER(LTRIM(RTRIM(coa.access_company_type))) = LOWER(LTRIM(RTRIM(ISNULL(bc.company_type, ''))))
                              ))
                          )
                      )
                  )
                ORDER BY o.created_at DESC, o.id DESC;", new { CompanyId = companyId });
            return rows.ToList();
        }
    }
}
