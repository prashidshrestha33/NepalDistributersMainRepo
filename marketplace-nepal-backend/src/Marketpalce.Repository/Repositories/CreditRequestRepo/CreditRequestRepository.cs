using Dapper;
using Marketplace.Model.Models;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.CreditRequestRepo
{
    public class CreditRequestRepository : ICreditRequestRepository
    {
        private readonly IDbConnection _db;

        public CreditRequestRepository(IDbConnection db)
        {
            _db = db;
        }

        public async Task<List<(string StaticValueKey, string StaticData, string StaticDesc)>> GetCreditConfigRowsAsync()
        {
            var rows = await _db.QueryAsync<(string StaticValueKey, string StaticData, string StaticDesc)>(@"
                SELECT ISNULL(static_value, '') AS StaticValueKey, ISNULL(static_data, '') AS StaticData, ISNULL(Static_desc, '') AS StaticDesc
                FROM dbo.static_value WHERE Catalog_id = 6");
            return rows.ToList();
        }

        public async Task<decimal> GetCreditUnitPriceAsync()
        {
            decimal unitPrice = 500;
            var priceStr = await _db.ExecuteScalarAsync<string>(
                "SELECT TOP 1 static_value FROM dbo.static_value WHERE Catalog_id = 6 AND (LOWER(Static_desc) LIKE '%price per credit%' OR LOWER(Static_desc) LIKE '%price per cradit%')");
            if (!string.IsNullOrWhiteSpace(priceStr) && decimal.TryParse(priceStr, out var parsedPrice) && parsedPrice > 0)
                unitPrice = parsedPrice;
            return unitPrice;
        }

        public Task<long> InsertCreditRequestAsync(long companyId, long? userId, int quantity, decimal unitPrice, decimal totalPrice, string? remarks)
        {
            return _db.QuerySingleAsync<long>(@"
                INSERT INTO dbo.credit_request (company_id, user_id, quantity, unit_price, price, remarks, status)
                OUTPUT INSERTED.request_id
                VALUES (@CompanyId, @UserId, @Quantity, @UnitPrice, @Price, @Remarks, 'pending');",
                new { CompanyId = companyId, UserId = userId, Quantity = quantity, UnitPrice = unitPrice, Price = totalPrice, Remarks = remarks });
        }

        public Task<long> InsertReceiptUploadAsync(long companyId, long requestId, long? userId, string imageFileName)
        {
            return _db.QuerySingleAsync<long>(@"
                INSERT INTO dbo.Global_Uploades (company_id, request_id, user_id, image)
                OUTPUT INSERTED.id
                VALUES (@CompanyId, @RequestId, @UserId, @Image);",
                new { CompanyId = companyId, RequestId = requestId, UserId = userId, Image = imageFileName });
        }

        public Task UpdateRequestImageAsync(long requestId, long imageId, bool resetPending = false)
        {
            var sql = resetPending
                ? "UPDATE dbo.credit_request SET image_id = @ImageId, status = 'pending' WHERE request_id = @RequestId"
                : "UPDATE dbo.credit_request SET image_id = @ImageId WHERE request_id = @RequestId";
            return _db.ExecuteAsync(sql, new { ImageId = imageId, RequestId = requestId });
        }

        public Task<string?> GetCompanyNameAsync(long companyId)
        {
            return _db.ExecuteScalarAsync<string?>(
                "SELECT TOP 1 name FROM dbo.companies WHERE id = @CompanyId",
                new { CompanyId = companyId });
        }

        public async Task<List<CreditRecipientDto>> GetAdminRecipientsAsync()
        {
            var admins = await _db.QueryAsync<CreditRecipientDto>(@"
                SELECT DISTINCT u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                FROM dbo.users u
                INNER JOIN dbo.companies c ON c.id = u.company_id
                WHERE UPPER(ISNULL(c.company_type, '')) = 'ADMIN'");
            return admins.ToList();
        }

        public Task<long?> GetOwnerCompanyIdAsync(long requestId)
        {
            return _db.ExecuteScalarAsync<long?>(
                "SELECT company_id FROM dbo.credit_request WHERE request_id = @RequestId",
                new { RequestId = requestId });
        }

        public Task<IEnumerable<dynamic>> GetAllCreditRequestsAsync()
        {
            const string sql = @"
                SELECT
                    cr.request_id AS RequestId,
                    cr.company_id AS CompanyId,
                    c.name AS CompanyName,
                    c.company_type AS CompanyType,
                    cr.user_id AS UserId,
                    u.full_name AS UserName,
                    u.email AS UserEmail,
                    cr.quantity AS Quantity,
                    cr.unit_price AS UnitPrice,
                    cr.price AS Price,
                    cr.image_id AS ImageId,
                    gu.image AS ReceiptImage,
                    cr.remarks AS Remarks,
                    cr.status AS Status,
                    cr.created_at AS CreatedAt,
                    cr.approved_at AS ApprovedAt
                FROM dbo.credit_request cr
                LEFT JOIN dbo.companies c ON c.id = cr.company_id
                LEFT JOIN dbo.users u ON u.id = cr.user_id
                LEFT JOIN dbo.Global_Uploades gu ON gu.id = cr.image_id
                ORDER BY cr.created_at DESC;";
            return _db.QueryAsync<dynamic>(sql);
        }

        public Task<CreditRequestRowDto?> GetCreditRequestByIdAsync(long requestId)
        {
            return _db.QueryFirstOrDefaultAsync<CreditRequestRowDto>(@"
                SELECT request_id AS RequestId, company_id AS CompanyId, quantity AS Quantity, unit_price AS UnitPrice, status AS Status
                FROM dbo.credit_request WHERE request_id = @RequestId",
                new { RequestId = requestId });
        }

        public async Task ApproveRequestAndAddCreditsAsync(long requestId, long companyId, int finalQty, decimal finalPrice, string adminEmail)
        {
            await _db.ExecuteAsync(@"
                UPDATE dbo.credit_request
                SET quantity = @Qty, price = @Price, status = 'approved', approved_at = SYSUTCDATETIME(), approved_by = @ApprovedBy
                WHERE request_id = @RequestId;",
                new { Qty = finalQty, Price = finalPrice, ApprovedBy = adminEmail, RequestId = requestId });

            var newBalance = await _db.QuerySingleOrDefaultAsync<int?>(
                "UPDATE dbo.companies SET credits = ISNULL(credits, 0) + @Qty, updated_at = SYSUTCDATETIME() OUTPUT INSERTED.credits WHERE id = @CompanyId;",
                new { Qty = finalQty, CompanyId = companyId });

            await _db.ExecuteAsync(@"
                INSERT INTO dbo.company_credit_history (company_id, change_amount, balance_after, activity, reference_id, created_at, created_by)
                VALUES (@CompanyId, @ChangeAmount, @BalanceAfter, @Activity, @ReferenceId, SYSUTCDATETIME(), @CreatedBy);",
                new
                {
                    CompanyId = companyId,
                    ChangeAmount = finalQty,
                    BalanceAfter = newBalance,
                    Activity = $"Credit Request #{requestId} Approved",
                    ReferenceId = requestId,
                    CreatedBy = adminEmail
                });
        }

        public async Task<List<CreditRecipientDto>> GetApprovalRecipientsAsync(long requestId, long companyId)
        {
            var recipients = await _db.QueryAsync<CreditRecipientDto>(@"
                SELECT DISTINCT u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                FROM dbo.users u
                INNER JOIN dbo.credit_request cr ON cr.request_id = @RequestId
                WHERE u.company_id = @CompanyId
                  AND (u.id = cr.user_id OR UPPER(ISNULL(u.role, '')) = 'CADMIN')",
                new { RequestId = requestId, CompanyId = companyId });
            return recipients.ToList();
        }

        public Task<CreditIssueInfoDto?> GetIssueInfoAsync(long requestId)
        {
            return _db.QueryFirstOrDefaultAsync<CreditIssueInfoDto>(@"
                SELECT cr.request_id AS RequestId, u.email AS UserEmail, u.full_name AS UserName, c.name AS CompanyName
                FROM dbo.credit_request cr
                LEFT JOIN dbo.users u ON u.id = cr.user_id
                LEFT JOIN dbo.companies c ON c.id = cr.company_id
                WHERE cr.request_id = @RequestId",
                new { RequestId = requestId });
        }
    }
}
