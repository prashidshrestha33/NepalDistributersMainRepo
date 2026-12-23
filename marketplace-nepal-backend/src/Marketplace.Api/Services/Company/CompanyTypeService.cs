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
        public CompanyTypeService(ICompanyTypeRepository  companyTypeRepository, IEmailService emailService, IConfiguration config)
        {
            _config = config;
            _companyTypeRepository = companyTypeRepository;
            _emailService = emailService;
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

            var html = $@"
        <h3>Complete Your Registration</h3>
        <p>Please click the button below to complete company registration:</p>
        <p style='margin: 20px 0;'>
            <a href='{registrationLink}'
               target=""_blank""
               style='padding:12px 24px;background:#465fff;color:#fff;
               text-decoration:none;border-radius:6px;font-weight:bold;display:inline-block;'>
               Complete Registration
            </a>
        </p>
        <p>Or paste this link into your browser:</p>
        <p><a href='{registrationLink}'>{registrationLink}</a></p>
        <p>This link expires in 24 hours.</p>
    ";

            await _emailService.SendAsync(
                email,
                "Complete Your Registration",
                html
            );

        }
    }
}
