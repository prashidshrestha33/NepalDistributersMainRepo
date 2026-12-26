using Marketpalce.Repository.Repositories.ComponyRepo;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketplace.Api.Models;
using Marketplace.Api.Services.EmailService;
using Marketplace.Model.Models;
using Marketplace.Models;
using System.Security.Claims;

namespace Marketplace.Api.Services.Company
{
    public class CompanyTypeService : ICompanyTypeService
    {
        private readonly IConfiguration _config;
        private readonly ICompanyTypeRepository _companyTypeRepository;
        private readonly IEmailService _emailService;
        private readonly IStaticValueRepository _staticValueRepo;
        public CompanyTypeService(ICompanyTypeRepository  companyTypeRepository, IEmailService emailService, IConfiguration config, IStaticValueRepository staticValueRepo)
        {
            _config = config;
            _companyTypeRepository = companyTypeRepository;
            _emailService = emailService;
            _staticValueRepo = staticValueRepo;
        }

        public Task<List<StaticValue>> GetCompanyTypesAsync()
        {
            return _companyTypeRepository.GetCompanyTypesAsync();
        }
        public async Task SendRegistrationEmailAsync( string email, string componeyid,string componeyName,string role)
        {
            var payload = new RegistrationEmailPayload
            {
                CompanyEmail = email,
                CompanyId = componeyid,
                CompanyName = componeyName,
                role = role,
                Expiry = DateTime.UtcNow.AddHours(24)
            };

            var encryptedData = EncryptionHelper.Encrypt(payload);

            var urlEncoded = Uri.EscapeDataString(encryptedData);

            var baseUrl = _config["AppSettings:FrontendBaseUrl"];
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                baseUrl = "http://localhost:4200";
            }

            var registrationLink = $"{baseUrl.TrimEnd('/')}/signup?token={urlEncoded}";

            var placeholders = new Dictionary<string, string>
            {
                { "#registrationLink#", registrationLink },
                { "#Role#", System.Net.WebUtility.HtmlEncode(role ?? string.Empty) },
                { "#CompanyName#", System.Net.WebUtility.HtmlEncode(componeyName ?? "Nepal Distributors") }
            };

            var html = await Marketplace.Api.Services.Helper.MailHelper.GetTemplateAsync(_staticValueRepo, "UserRegistrationTemplate", placeholders, "Complete Your Registration");
            if (string.IsNullOrWhiteSpace(html))
            {
                var bodyHtml = $@"
                <h3 style=""margin-top:0;color:#0f172a;"">You're Invited to Join</h3>
                <p>Please click the button below to complete your user registration:</p>
                <p style=""margin: 24px 0; text-align:center;"">
                    <a href=""{registrationLink}""
                       target=""_blank""
                       style=""padding:12px 26px;background:#0D9488;color:#ffffff;
                       text-decoration:none;border-radius:10px;font-weight:700;display:inline-block;"">
                       Complete Registration
                    </a>
                </p>
                <p style=""font-size:12px;color:#64748b;"">Or paste this link into your browser:</p>
                <p style=""font-size:12px;word-break:break-all;""><a href=""{registrationLink}"" style=""color:#0D9488;"">{registrationLink}</a></p>
                <p style=""font-size:12px;color:#64748b;"">This link expires in 24 hours.</p>";
                html = Marketplace.Api.Services.Helper.MailHelper.WrapEmail("Complete Your Registration", bodyHtml);
            }

            await _emailService.SendAsync(
                email,
                "Complete Your Registration",
                html
            );

        }
    }
}
