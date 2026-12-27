using Marketpalce.Repository.Repositories.CreditRequestRepo;
using Marketpalce.Repository.Repositories.OrderRepo;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketplace.Api.Services.EmailService;
using Marketplace.Api.Services.FcmNotificationService;
using Marketplace.Api.Services.Helper;
using Marketplace.Model.Models;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.CreditRequestService
{
    public class CreditRequestService : ICreditRequestService
    {
        private readonly ICreditRequestRepository _repo;
        private readonly IEmailService _emailService;
        private readonly IStaticValueRepository _staticValueRepo;
        private readonly IFcmNotificationService _fcmService;
        private readonly IOrderRepository _orderRepo;
        private static readonly string[] AllowedReceiptExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".pdf", ".webp" };

        public CreditRequestService(
            ICreditRequestRepository repo,
            IEmailService emailService,
            IStaticValueRepository staticValueRepo,
            IFcmNotificationService fcmService,
            IOrderRepository orderRepo)
        {
            _repo = repo;
            _emailService = emailService;
            _staticValueRepo = staticValueRepo;
            _fcmService = fcmService;
            _orderRepo = orderRepo;
        }

        public async Task<CreditConfigDto> GetConfigAsync()
        {
            var rows = await _repo.GetCreditConfigRowsAsync();
            var cfg = new CreditConfigDto();

            foreach (var r in rows)
            {
                var d = r.StaticDesc.Trim().ToLowerInvariant();
                if (d.Contains("price per credit") || d.Contains("price per cradit"))
                {
                    if (decimal.TryParse(r.StaticValueKey, out var p) && p > 0)
                        cfg.CreditPrice = p;
                }
                else if (d.Contains("per order seller"))
                {
                    int.TryParse(r.StaticValueKey, out var s);
                    cfg.SellerPerOrder = s;
                }
                else if (d.Contains("per order buyer"))
                {
                    int.TryParse(r.StaticValueKey, out var b);
                    cfg.BuyerPerOrder = b;
                }
                else if (d.Contains("use multi credit"))
                {
                    cfg.UseMultiCredit = string.IsNullOrWhiteSpace(r.StaticValueKey) ? "y" : r.StaticValueKey.Trim().ToLowerInvariant();
                }
                else if (d.Contains("qr link") || d.Contains("qr linl"))
                {
                    cfg.QrImage = r.StaticValueKey;
                }
                else if (d.Contains("remarks text") && !string.IsNullOrWhiteSpace(r.StaticValueKey))
                {
                    cfg.RemarksText = r.StaticValueKey;
                }
            }

            return cfg;
        }

        public async Task<(bool Success, long RequestId, string Message)> SubmitAsync(
            long companyId, long? userId, int quantity, string? remarks, IFormFile? file)
        {
            if (companyId <= 0 || quantity <= 0)
                return (false, 0, "Valid company and credit quantity are required.");

            decimal unitPrice = await _repo.GetCreditUnitPriceAsync();
            decimal totalPrice = quantity * unitPrice;

            string? savedFileName = null;
            if (file != null && file.Length > 0)
            {
                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                if (Array.IndexOf(AllowedReceiptExtensions, ext) == -1)
                    return (false, 0, "Invalid receipt file type.");

                savedFileName = $"receipt_{Guid.NewGuid()}{ext}";
                var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
                if (!Directory.Exists(uploadPath))
                    Directory.CreateDirectory(uploadPath);

                using var fs = new FileStream(Path.Combine(uploadPath, savedFileName), FileMode.Create);
                await file.CopyToAsync(fs);
            }

            long requestId = await _repo.InsertCreditRequestAsync(companyId, userId, quantity, unitPrice, totalPrice, remarks);

            if (!string.IsNullOrEmpty(savedFileName))
            {
                long imageId = await _repo.InsertReceiptUploadAsync(companyId, requestId, userId, savedFileName);
                await _repo.UpdateRequestImageAsync(requestId, imageId, resetPending: false);
            }

            await NotifyAdminsAsync(companyId, quantity, requestId);
            return (true, requestId, "Credit request submitted successfully.");
        }

        public async Task<(bool Success, int StatusCode, long ImageId, string? FileName, string? Message)> ReuploadReceiptAsync(
            long requestId, long companyId, long? userId, IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return (false, 400, 0, null, "Receipt file is required.");
            if (file.Length > 10 * 1024 * 1024)
                return (false, 400, 0, null, "File exceeds 10 MB limit.");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (Array.IndexOf(AllowedReceiptExtensions, ext) == -1)
                return (false, 400, 0, null, "Invalid receipt file type.");

            var ownerCompanyId = await _repo.GetOwnerCompanyIdAsync(requestId);
            if (!ownerCompanyId.HasValue || ownerCompanyId.Value != companyId)
                return (false, 404, 0, null, "Credit request not found for this company.");

            var savedFileName = $"receipt_{Guid.NewGuid()}{ext}";
            var uploadPath = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
            if (!Directory.Exists(uploadPath))
                Directory.CreateDirectory(uploadPath);

            using (var fs = new FileStream(Path.Combine(uploadPath, savedFileName), FileMode.Create))
            {
                await file.CopyToAsync(fs);
            }

            long imageId = await _repo.InsertReceiptUploadAsync(companyId, requestId, userId, savedFileName);
            await _repo.UpdateRequestImageAsync(requestId, imageId, resetPending: true);

            return (true, 200, imageId, savedFileName, null);
        }

        public Task<IEnumerable<dynamic>> GetAllAsync()
        {
            return _repo.GetAllCreditRequestsAsync();
        }

        public async Task<(bool Success, int StatusCode, string Message)> ApproveAsync(long requestId, int? overrideQuantity, string adminEmail)
        {
            var req = await _repo.GetCreditRequestByIdAsync(requestId);
            if (req == null)
                return (false, 404, "Credit request not found.");

            if (string.Equals(req.Status, "approved", StringComparison.OrdinalIgnoreCase))
                return (false, 400, "Credit request is already approved.");

            int finalQty = (overrideQuantity.HasValue && overrideQuantity.Value > 0) ? overrideQuantity.Value : req.Quantity;
            decimal unitPrice = req.UnitPrice ?? 500m;
            decimal finalPrice = finalQty * unitPrice;

            await _repo.ApproveRequestAndAddCreditsAsync(requestId, req.CompanyId, finalQty, finalPrice, adminEmail);
            await NotifyApprovalRecipientsAsync(requestId, req.CompanyId, finalQty);

            return (true, 200, $"Approved {finalQty} credits for company.");
        }

        public async Task<(bool Success, string Message)> SendIssueMailAsync(long requestId, string? subject, string? message, string? toEmail)
        {
            var info = await _repo.GetIssueInfoAsync(requestId);
            string? recipient = !string.IsNullOrWhiteSpace(toEmail) ? toEmail : info?.UserEmail;
            if (string.IsNullOrWhiteSpace(recipient))
                return (false, "No recipient email found for this request.");

            var finalSubject = subject ?? $"Credit Request #{requestId} Update";
            var userName = WebUtility.HtmlEncode(info?.UserName ?? "Partner");
            var companyName = WebUtility.HtmlEncode(info?.CompanyName ?? "");
            var encodedMsg = WebUtility.HtmlEncode(message ?? "");

            var placeholders = new Dictionary<string, string>
            {
                { "#UserName#", userName },
                { "#RequestId#", requestId.ToString() },
                { "#CompanyName#", companyName },
                { "#Message#", encodedMsg }
            };

            var html = await MailHelper.GetTemplateAsync(_staticValueRepo, "CreditRequestMailTemplate", placeholders, finalSubject);
            if (string.IsNullOrWhiteSpace(html))
            {
                var bodyHtml = $@"
                <p>Hello <strong>{userName}</strong>,</p>
                <p>Regarding your Credit Request <strong>#{requestId}</strong> ({companyName}):</p>
                <div style=""background:#f8fafc;border:1px solid #e2e8f0;border-radius:10px;padding:14px 16px;margin:16px 0;"">
                    {encodedMsg}
                </div>
                <p>Regards,<br/><strong>Nepal Distributors Admin</strong></p>";
                html = MailHelper.WrapEmail(finalSubject, bodyHtml);
            }

            await _emailService.SendAsync(recipient, finalSubject, html);
            return (true, $"Email sent to {recipient}.");
        }

        private async Task NotifyAdminsAsync(long companyId, int quantity, long requestId)
        {
            try
            {
                var companyName = await _repo.GetCompanyNameAsync(companyId) ?? $"Company #{companyId}";
                var admins = await _repo.GetAdminRecipientsAsync();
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
        }

        private async Task NotifyApprovalRecipientsAsync(long requestId, long companyId, int finalQty)
        {
            try
            {
                var recipients = await _repo.GetApprovalRecipientsAsync(requestId, companyId);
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
        }
    }
}
