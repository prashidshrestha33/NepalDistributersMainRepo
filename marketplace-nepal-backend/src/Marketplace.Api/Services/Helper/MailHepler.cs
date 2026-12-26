using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketplace.Model.Models;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.Helper
{
    public static class MailHelper
    {
        public static string WrapEmail(string title, string bodyHtml)
        {
            return $@"<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>{System.Net.WebUtility.HtmlEncode(title)}</title>
</head>
<body style=""margin:0; padding:0; font-family: 'Segoe UI', Arial, sans-serif; background-color:#f1f5f9; color:#0f172a;"">
    <table width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background-color:#f1f5f9; padding: 32px 12px;"">
        <tr>
            <td align=""center"">
                <table width=""600"" cellpadding=""0"" cellspacing=""0"" style=""max-width:600px; width:100%; background-color:#ffffff; border-radius:16px; overflow:hidden; border:1px solid #e2e8f0; box-shadow:0 8px 24px rgba(15,23,42,0.08);"">
                    <!-- Branded Header (matches Login & Dashboard theme) -->
                    <tr>
                        <td align=""center"" style=""padding: 28px 24px; background: linear-gradient(135deg, #0B1220 0%, #0F172A 55%, #115E59 100%); background-color:#0F172A;"">
                            <table cellpadding=""0"" cellspacing=""0"" style=""margin:0 auto;"">
                                <tr>
                                    <td style=""vertical-align:middle; padding-right:10px;"">
                                        <div style=""width:38px; height:38px; border-radius:10px; background-color:#0D9488; color:#ffffff; font-size:18px; font-weight:800; line-height:38px; text-align:center;"">
                                            ND
                                        </div>
                                    </td>
                                    <td style=""vertical-align:middle; text-align:left;"">
                                        <div style=""font-size:18px; font-weight:800; letter-spacing:0.4px; color:#ffffff;"">
                                            NEPAL <span style=""color:#5EEAD4;"">DISTRIBUTORS</span>
                                        </div>
                                        <div style=""font-size:11px; color:#cbd5e1; letter-spacing:0.5px;"">
                                            B2B Supply &amp; Distribution Network
                                        </div>
                                    </td>
                                </tr>
                            </table>
                            <div style=""margin-top:16px; font-size:20px; font-weight:700; color:#ffffff;"">
                                {System.Net.WebUtility.HtmlEncode(title)}
                            </div>
                        </td>
                    </tr>

                    <!-- Body -->
                    <tr>
                        <td style=""padding: 30px 32px; font-size:14px; line-height:1.65; color:#334155;"">
                            {bodyHtml}
                        </td>
                    </tr>

                    <!-- Footer -->
                    <tr>
                        <td style=""background-color:#0F172A; color:#cbd5e1; padding:20px 32px; font-size:12px; text-align:center;"">
                            <p style=""margin:0 0 6px 0; color:#ffffff; font-weight:600;"">Nepal Distributors</p>
                            <p style=""margin:0 0 8px 0;"">Kathmandu, Nepal &nbsp;|&nbsp; <a href=""mailto:info@nepaldistributors.com"" style=""color:#5EEAD4; text-decoration:none;"">info@nepaldistributors.com</a></p>
                            <p style=""margin:0; font-size:11px; color:#94a3b8;"">&copy; {DateTime.UtcNow.Year} Nepal Distributors. All Rights Reserved.</p>
                        </td>
                    </tr>
                </table>
            </td>
        </tr>
    </table>
</body>
</html>";
        }

        /// <summary>
        /// Get OTP email template and replace placeholders using the unified branded layout.
        /// </summary>
        public static async Task<string?> GetTemplateAsync(
            IStaticValueRepository repo,
            string templateKey,
            Dictionary<string, string> placeholders,
            string title = "Verification & Security")
        {
            if (repo == null) throw new ArgumentNullException(nameof(repo));
            if (string.IsNullOrWhiteSpace(templateKey))
                throw new ArgumentNullException(nameof(templateKey));

            var filter = new StaticValueFilter
            {
                key = templateKey
            };

            var item = await repo.GetSingleAsync(filter);
            if (item == null) return null;

            string rawBody = item.StaticData ?? "";
            // Remove broken <img> tags (e.g. missing OTP Icon URL) so no broken image icon appears in email clients
            rawBody = Regex.Replace(rawBody, @"<img[^>]*>", string.Empty, RegexOptions.IgnoreCase);

            // Wrap in unified table if the DB snippet is a <tr>...</tr>, or directly as body
            string innerContent = rawBody.TrimStart().StartsWith("<tr", StringComparison.OrdinalIgnoreCase)
                ? $@"<table width=""100%"" cellpadding=""0"" cellspacing=""0"">{rawBody}</table>"
                : rawBody;

            string template = WrapEmail(title, innerContent);

            if (placeholders != null)
            {
                foreach (var pair in placeholders)
                {
                    template = template.Replace(pair.Key, pair.Value);
                }
            }

            // Ensure #CNAME# is never left unreplaced
            template = template.Replace("#CNAME#", "Nepal Distributors");

            return template;
        }

        public static async Task<string> RenderEmailAsync(
            IStaticValueRepository repo,
            string templateKey,
            string title,
            string fallbackBodyHtml,
            Dictionary<string, string>? placeholders = null)
        {
            var dict = placeholders ?? new Dictionary<string, string>();
            var html = await GetTemplateAsync(repo, templateKey, dict, title);
            if (!string.IsNullOrWhiteSpace(html)) return html;

            var renderedFallback = fallbackBodyHtml;
            foreach (var kv in dict)
            {
                renderedFallback = renderedFallback.Replace(kv.Key, kv.Value ?? string.Empty);
            }
            renderedFallback = renderedFallback.Replace("#CNAME#", "Nepal Distributors");
            return WrapEmail(title, renderedFallback);
        }
    }
}
