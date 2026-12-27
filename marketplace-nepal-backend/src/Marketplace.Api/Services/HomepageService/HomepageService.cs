using Marketpalce.Repository.Repositories.HomepageRepo;
using System.Linq;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.HomepageService
{
    public class HomepageService : IHomepageService
    {
        private readonly IHomepageRepository _repo;

        public HomepageService(IHomepageRepository repo)
        {
            _repo = repo;
        }

        public async Task<object> GetHomepageDataAsync()
        {
            var staticValues = await _repo.GetStaticValuesAsync();

            var heroBanners = staticValues
                .Where(x => x.CatalogName == "HeroBanners")
                .Select(x => new
                {
                    imageUrl = x.StaticValueKey,
                    caption = x.StaticData,
                    displayOrder = x.DisplayOrder
                })
                .ToList();

            var aboutUsRaw = staticValues.FirstOrDefault(x => x.CatalogName == "AboutUs");
            var aboutUs = aboutUsRaw != null ? new
            {
                imageUrl = aboutUsRaw.StaticValueKey,
                description = aboutUsRaw.StaticData
            } : null;

            var services = staticValues
                .Where(x => x.CatalogName == "Services")
                .Select(x => new
                {
                    title = x.StaticValueKey,
                    description = x.StaticData,
                    displayOrder = x.DisplayOrder
                })
                .ToList();

            var contactInfo = staticValues
                .Where(x => x.CatalogName == "ContactInfo")
                .ToDictionary(
                    x => ((string)x.StaticValueKey).ToLower(),
                    x => (string)x.StaticData
                );

            var brands = staticValues
                .Where(x => x.CatalogName == "Brand")
                .Select(x => new
                {
                    name = x.StaticData,
                    logo = x.StaticValueKey
                })
                .ToList();

            var advertisements = staticValues
                .Where(x => x.CatalogName == "Advertisements")
                .Select(x => new
                {
                    title = x.StaticData,
                    imageUrl = x.StaticValueKey,
                    displayOrder = x.DisplayOrder
                })
                .ToList();

            var privacyPolicy = staticValues
                .Where(x => x.CatalogName == "PrivacyPolicy")
                .Select(x => new
                {
                    title = x.StaticValueKey,
                    content = x.StaticData,
                    displayOrder = x.DisplayOrder
                })
                .ToList();

            var termsAndConditions = staticValues
                .Where(x => x.CatalogName == "TermsAndConditions")
                .Select(x => new
                {
                    title = x.StaticValueKey,
                    content = x.StaticData,
                    displayOrder = x.DisplayOrder
                })
                .ToList();

            var testimonials = staticValues
                .Where(x => x.CatalogName == "Testimonials")
                .Select(x => new
                {
                    clientName = x.StaticValueKey,
                    testimonial = x.StaticData,
                    displayOrder = x.DisplayOrder
                })
                .ToList();

            var premierBrands = staticValues
                .Where(x => x.CatalogName == "PremierBrands")
                .Select(x => new
                {
                    name = x.StaticData,
                    logo = x.StaticValueKey,
                    displayOrder = x.DisplayOrder
                })
                .ToList();

            var categories = await _repo.GetFeaturedCategoriesAsync();
            var products = await _repo.GetFeaturedProductsAsync();

            return new
            {
                heroBanners,
                aboutUs,
                services,
                categories,
                products,
                brands,
                contactInfo,
                advertisements,
                privacyPolicy,
                termsAndConditions,
                testimonials,
                premierBrands
            };
        }
    }
}
