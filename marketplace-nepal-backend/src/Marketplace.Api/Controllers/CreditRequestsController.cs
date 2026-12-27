using Dapper;
using Marketpalce.Repository.Repositories.OrderRepo;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketplace.Api.Filters;
using Marketplace.Api.Services.EmailService;
using Marketplace.Api.Services.FcmNotificationService;
using Marketplace.Api.Services.Helper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Marketplace.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CreditRequestsController : ControllerBase
    {
        private readonly IDbConnection _db;
        private readonly IEmailService _emailService;
        private readonly IStaticValueRepository _staticValueRepo;
        private readonly IFcmNotificationService _fcmService;
        private readonly IOrderRepository _orderRepo;

        public CreditRequestsController(
            IDbConnection db,
            IEmailService emailService,
            IStaticValueRepository staticValueRepo,
            IFcmNotificationService fcmService,
            IOrderRepository orderRepo)
        {
            _db = db;
            _emailService = emailService;
            _staticValueRepo = staticValueRepo;
            _fcmService = fcmService;
            _orderRepo = orderRepo;
        }

        private async Task EnsureCreditTablesAsync()
        {
            const string ddl = @"
                IF OBJECT_ID('dbo.credit_request', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.credit_request (
                        request_id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        company_id BIGINT NOT NULL,
                        user_id BIGINT NULL,
                        quantity INT NOT NULL,
                        unit_price DECIMAL(18,2) NOT NULL DEFAULT 500,
                        price DECIMAL(18,2) NOT NULL,
                        image_id BIGINT NULL,
                        remarks NVARCHAR(500) NULL,
                        status NVARCHAR(30) NOT NULL DEFAULT 'pending',
                        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME(),
                        approved_at DATETIMEOFFSET NULL,
                        approved_by NVARCHAR(255) NULL
                    );
                END
                IF OBJECT_ID('dbo.Global_Uploades', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.Global_Uploades (
                        id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        company_id BIGINT NOT NULL,
                        request_id BIGINT NULL,
                        user_id BIGINT NULL,
                        image NVARCHAR(500) NOT NULL,
                        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME()
                    );
                END
                ELSE
                BEGIN
                    IF COL_LENGTH('dbo.Global_Uploades', 'request_id') IS NULL
                        ALTER TABLE dbo.Global_Uploades ADD request_id BIGINT NULL;
                    IF COL_LENGTH('dbo.Global_Uploades', 'company_id') IS NULL
                        ALTER TABLE dbo.Global_Uploades ADD company_id BIGINT NULL;
                    IF COL_LENGTH('dbo.Global_Uploades', 'user_id') IS NULL
                        ALTER TABLE dbo.Global_Uploades ADD user_id BIGINT NULL;
                    IF COL_LENGTH('dbo.Global_Uploades', 'image') IS NULL
                        ALTER TABLE dbo.Global_Uploades ADD image NVARCHAR(500) NULL;
                END";
            await _db.ExecuteAsync(ddl);
        }

        [HttpGet("config")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCreditConfig()
        {
            var rows = (await _db.QueryAsync<(string StaticValueKey, string StaticData, string StaticDesc)>(
                @"SELECT ISNULL(static_value, '') AS StaticValueKey, ISNULL(static_data, '') AS StaticData, ISNULL(Static_desc, '') AS StaticDesc
                  FROM dbo.static_value WHERE Catalog_id = 6")).ToList();

            decimal creditPrice = 500;
            int sellerPerOrder = 1;
            int buyerPerOrder = 1;
            string useMultiCredit = "y";
            string qrImage = "";
            string remarksText = "Please mention your name, email, and amount of credit you want to buy in the receipt remarks";

            foreach (var r in rows)
            {
                var d = r.StaticDesc.Trim().ToLowerInvariant();
                if (d.Contains("price per credit") || d.Contains("price per cradit"))
                {
                    decimal.TryParse(r.StaticValueKey, out creditPrice);
                }
                else if (d.Contains("per order seller"))
                {
                    int.TryParse(r.StaticValueKey, out sellerPerOrder);
                }
                else if (d.Contains("per order buyer"))
                {
                    int.TryParse(r.StaticValueKey, out buyerPerOrder);
                }
                else if (d.Contains("use multi credit"))
                {
                    useMultiCredit = string.IsNullOrWhiteSpace(r.StaticValueKey) ? "y" : r.StaticValueKey.Trim().ToLowerInvariant();
                }
                else if (d.Contains("qr link") || d.Contains("qr linl"))
                {
                    qrImage = r.StaticValueKey;
                }
                else if (d.Contains("remarks text"))
                {
                    if (!string.IsNullOrWhiteSpace(r.StaticValueKey))
                        remarksText = r.StaticValueKey;
                }
            }

            return Ok(new
            {
                success = true,
                creditPrice = creditPrice > 0 ? creditPrice : 500,
                sellerPerOrder,
                buyerPerOrder,
                useMultiCredit,
                qrImage,
                remarksText
            });
        }

        [HttpPost("submit")]
        [AllowAnonymous]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> SubmitCreditRequest(
            [FromForm] long companyId,
            [FromForm] long? userId,
            [FromForm] int quantity,
            [FromForm] string? remarks,
            IFormFile? file)
        {
            if (companyId <= 0 || quantity <= 0)
                return BadRequest(new { success = false, message = "Valid company and credit quantity are required." });

            await EnsureCreditTablesAsync();

            // Read price per credit from Catalog 6
            decimal unitPrice = 500;
            var priceStr = await _db.ExecuteScalarAsync<string>(
                "SELECT TOP 1 static_value FROM dbo.static_value WHERE Catalog_id = 6 AND (LOWER(Static_desc) LIKE '%price per credit%' OR LOWER(Static_desc) LIKE '%price per cradit%')");
            if (!string.IsNullOrWhiteSpace(priceStr) && decimal.TryParse(priceStr, out var parsedPrice) && parsedPrice > 0)
                unitPrice = parsedPrice;

            decimal totalPrice = quantity * unitPrice;

            string? savedFileName = null;
            if (file != null && file.Length > 0)
            {
                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                var allowed = new[] { ".jpg", ".jpeg", ".png", ".gif", ".pdf", ".webp" };
                if (Array.IndexOf(allowed, ext) == -1)
                    return BadRequest(new { success = false, message = "Invalid receipt file type." });

                savedFileName = $"receipt_{Guid.NewGuid()}{ext}";
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
                if (!Directory.Exists(uploadPath))
                    Directory.CreateDirectory(uploadPath);

                using var fs = new FileStream(Path.Combine(uploadPath, savedFileName), FileMode.Create);
                await file.CopyToAsync(fs);
            }

            long requestId = await _db.QuerySingleAsync<long>(@"
                INSERT INTO dbo.credit_request (company_id, user_id, quantity, unit_price, price, remarks, status)
                OUTPUT INSERTED.request_id
                VALUES (@CompanyId, @UserId, @Quantity, @UnitPrice, @Price, @Remarks, 'pending');",
                new { CompanyId = companyId, UserId = userId, Quantity = quantity, UnitPrice = unitPrice, Price = totalPrice, Remarks = remarks });

            if (!string.IsNullOrEmpty(savedFileName))
            {
                long imageId = await _db.QuerySingleAsync<long>(@"
                    INSERT INTO dbo.Global_Uploades (company_id, request_id, user_id, image)
                    OUTPUT INSERTED.id
                    VALUES (@CompanyId, @RequestId, @UserId, @Image);",
                    new { CompanyId = companyId, RequestId = requestId, UserId = userId, Image = savedFileName });

                await _db.ExecuteAsync(
                    "UPDATE dbo.credit_request SET image_id = @ImageId WHERE request_id = @RequestId",
                    new { ImageId = imageId, RequestId = requestId });
            }

            // Notify Admin users (Push + Email) about new credit request
            try
            {
                var companyName = await _db.ExecuteScalarAsync<string?>(
                    "SELECT TOP 1 name FROM dbo.companies WHERE id = @CompanyId",
                    new { CompanyId = companyId }) ?? $"Company #{companyId}";

                var admins = (await _db.QueryAsync<(long UserId, long? CompanyId, string? Email, string? FmcToken)>(@"
                    SELECT DISTINCT u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                    FROM dbo.users u
                    INNER JOIN dbo.companies c ON c.id = u.company_id
                    WHERE UPPER(ISNULL(c.company_type, '')) = 'ADMIN'")).ToList();

                var placeholders = new Dictionary<string, string>
                {
                    { "#CompanyName#", companyName },
                    { "#Quantity#", quantity.ToString() },
                    { "#RequestId#", requestId.ToString() }
                };

                foreach (var admin in admins)
                {
                    if (!string.IsNullOrWhiteSpace(admin.FmcToken))
                    {
                        long notifId = 0;
                        try
                        {
                            notifId = await _orderRepo.InsertNotificationLogAsync(
                                admin.UserId, admin.CompanyId, "credit_request", admin.FmcToken, "p");
                            await _fcmService.SendTemplateNotificationAsync(
                                admin.FmcToken,
                                "PushCreditRequestSentTemplate",
                                "New Credit Request",
                                $"{companyName} requested {quantity} credits (Request #{requestId}).",
                                placeholders,
                                new Dictionary<string, string>
                                {
                                    { "type", "credit_request" },
                                    { "requestId", requestId.ToString() },
                                    { "url", "/management/credit-requests" }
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
                                "CreditRequestSentEmailTemplate",
                                "New Credit Request",
                                @"<h3 style=""margin-top:0;color:#0f172a;"">New Credit Request Received</h3>
                                  <p><strong>#CompanyName#</strong> submitted Credit Request <strong>##RequestId#</strong> for <strong>#Quantity#</strong> credits.</p>",
                                placeholders);
                            await _emailService.SendAsync(admin.Email, $"New Credit Request #{requestId} - {companyName}", html);
                        }
                        catch { }
                    }
                }
            }
            catch { }

            return Ok(new { success = true, requestId, message = "Credit request submitted successfully." });
        }

        [HttpPost("{requestId:long}/reupload")]
        [AllowAnonymous]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> ReuploadReceipt(long requestId, [FromForm] long companyId, [FromForm] long? userId, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { success = false, message = "Receipt file is required." });

            await EnsureCreditTablesAsync();

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            var savedFileName = $"receipt_{Guid.NewGuid()}{ext}";
            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
            if (!Directory.Exists(uploadPath))
                Directory.CreateDirectory(uploadPath);

            using (var fs = new FileStream(Path.Combine(uploadPath, savedFileName), FileMode.Create))
            {
                await file.CopyToAsync(fs);
            }

            long imageId = await _db.QuerySingleAsync<long>(@"
                INSERT INTO dbo.Global_Uploades (company_id, request_id, user_id, image)
                OUTPUT INSERTED.id
                VALUES (@CompanyId, @RequestId, @UserId, @Image);",
                new { CompanyId = companyId, RequestId = requestId, UserId = userId, Image = savedFileName });

            await _db.ExecuteAsync(
                "UPDATE dbo.credit_request SET image_id = @ImageId, status = 'pending' WHERE request_id = @RequestId",
                new { ImageId = imageId, RequestId = requestId });

            return Ok(new { success = true, imageId, fileName = savedFileName });
        }

        [HttpGet]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> GetAllCreditRequests()
        {
            await EnsureCreditTablesAsync();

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

            var list = await _db.QueryAsync<dynamic>(sql);
            return Ok(new { success = true, data = list });
        }

        public class ApproveCreditPayload
        {
            public int? Quantity { get; set; }
        }

        [HttpPost("{requestId:long}/approve")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> ApproveCreditRequest(long requestId, [FromBody] ApproveCreditPayload? payload = null)
        {
            await EnsureCreditTablesAsync();

            var req = await _db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT request_id, company_id, quantity, unit_price, status FROM dbo.credit_request WHERE request_id = @RequestId",
                new { RequestId = requestId });

            if (req == null)
                return NotFound(new { success = false, message = "Credit request not found." });

            if (string.Equals((string)req.status, "approved", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { success = false, message = "Credit request is already approved." });

            int finalQty = (payload?.Quantity != null && payload.Quantity > 0) ? payload.Quantity.Value : Convert.ToInt32(req.quantity);
            decimal unitPrice = req.unit_price != null ? Convert.ToDecimal(req.unit_price) : 500m;
            decimal finalPrice = finalQty * unitPrice;
            long companyId = Convert.ToInt64(req.company_id);
            var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";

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

            // Notify requesting company (Push + Email) that credits were added
            try
            {
                var recipients = (await _db.QueryAsync<(long UserId, long? CompanyId, string? Email, string? FmcToken)>(@"
                    SELECT DISTINCT u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                    FROM dbo.users u
                    INNER JOIN dbo.credit_request cr ON cr.request_id = @RequestId
                    WHERE u.company_id = @CompanyId
                      AND (u.id = cr.user_id OR UPPER(ISNULL(u.role, '')) = 'CADMIN')",
                    new { RequestId = requestId, CompanyId = companyId })).ToList();

                var placeholders = new Dictionary<string, string>
                {
                    { "#Quantity#", finalQty.ToString() },
                    { "#RequestId#", requestId.ToString() }
                };

                foreach (var r in recipients)
                {
                    if (!string.IsNullOrWhiteSpace(r.FmcToken))
                    {
                        long notifId = 0;
                        try
                        {
                            notifId = await _orderRepo.InsertNotificationLogAsync(
                                r.UserId, r.CompanyId, "credit_added", r.FmcToken, "p");
                            await _fcmService.SendTemplateNotificationAsync(
                                r.FmcToken,
                                "PushCreditAddedTemplate",
                                "Credits Added",
                                $"{finalQty} credits have been added to your account (Request #{requestId}).",
                                placeholders,
                                new Dictionary<string, string>
                                {
                                    { "type", "credit_added" },
                                    { "requestId", requestId.ToString() },
                                    { "url", "/management/orders" }
                                });
                            await _orderRepo.UpdateNotificationLogStatusAsync(notifId, "s");
                        }
                        catch
                        {
                            if (notifId > 0) try { await _orderRepo.UpdateNotificationLogStatusAsync(notifId, "e"); } catch { }
                        }
                    }
                    if (!string.IsNullOrWhiteSpace(r.Email))
                    {
                        try
                        {
                            var html = await MailHelper.RenderEmailAsync(
                                _staticValueRepo,
                                "CreditAddedEmailTemplate",
                                "Credits Added to Your Account",
                                @"<h3 style=""margin-top:0;color:#0f172a;"">Credits Approved!</h3>
                                  <p>Your Credit Request <strong>##RequestId#</strong> has been approved and <strong>#Quantity#</strong> credits have been added to your company account.</p>",
                                placeholders);
                            await _emailService.SendAsync(r.Email, $"Credits Added ({finalQty}) - Request #{requestId}", html);
                        }
                        catch { }
                    }
                }
            }
            catch { }

            return Ok(new { success = true, message = $"Approved {finalQty} credits for company." });
        }

        public class SendIssueMailPayload
        {
            public string Subject { get; set; } = "Credit Request Issue";
            public string Message { get; set; } = "";
            public string? ToEmail { get; set; }
        }

        [HttpPost("{requestId:long}/send-mail")]
        [AuthorizeRoles(CompanyTypes = "ADMIN", Roles = "admin")]
        public async Task<IActionResult> SendIssueMail(long requestId, [FromBody] SendIssueMailPayload payload)
        {
            await EnsureCreditTablesAsync();

            var info = await _db.QueryFirstOrDefaultAsync<dynamic>(@"
                SELECT cr.request_id, u.email AS UserEmail, u.full_name AS UserName, c.name AS CompanyName
                FROM dbo.credit_request cr
                LEFT JOIN dbo.users u ON u.id = cr.user_id
                LEFT JOIN dbo.companies c ON c.id = cr.company_id
                WHERE cr.request_id = @RequestId",
                new { RequestId = requestId });

            string? recipient = !string.IsNullOrWhiteSpace(payload?.ToEmail) ? payload.ToEmail : (string?)info?.UserEmail;
            if (string.IsNullOrWhiteSpace(recipient))
                return BadRequest(new { success = false, message = "No recipient email found for this request." });

            var subject = payload?.Subject ?? $"Credit Request #{requestId} Update";
            var userName = System.Net.WebUtility.HtmlEncode((string)(info?.UserName ?? "Partner"));
            var companyName = System.Net.WebUtility.HtmlEncode((string)(info?.CompanyName ?? ""));
            var encodedMsg = System.Net.WebUtility.HtmlEncode(payload?.Message ?? "");

            var placeholders = new Dictionary<string, string>
            {
                { "#UserName#", userName },
                { "#RequestId#", requestId.ToString() },
                { "#CompanyName#", companyName },
                { "#Message#", encodedMsg }
            };

            var html = await MailHelper.GetTemplateAsync(_staticValueRepo, "CreditRequestMailTemplate", placeholders, subject);
            if (string.IsNullOrWhiteSpace(html))
            {
                var bodyHtml = $@"
                <p>Hello <strong>{userName}</strong>,</p>
                <p>Regarding your Credit Request <strong>#{requestId}</strong> ({companyName}):</p>
                <div style=""background:#f8fafc;border:1px solid #e2e8f0;border-radius:10px;padding:14px 16px;margin:16px 0;"">
                    {encodedMsg}
                </div>
                <p>Regards,<br/><strong>Nepal Distributors Admin</strong></p>";
                html = MailHelper.WrapEmail(subject, bodyHtml);
            }

            await _emailService.SendAsync(recipient, subject, html);
            return Ok(new { success = true, message = $"Email sent to {recipient}." });
        }
    }
}
