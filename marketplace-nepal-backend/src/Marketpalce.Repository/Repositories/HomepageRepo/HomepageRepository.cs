using Dapper;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.HomepageRepo
{
    public class HomepageRepository : IHomepageRepository
    {
        private readonly IDbConnection _db;

        public HomepageRepository(IDbConnection db)
        {
            _db = db;
        }

        public async Task<List<dynamic>> GetStaticValuesAsync()
        {
            const string staticValuesSql = @"
                SELECT 
                    s.static_id as StaticId, 
                    s.Catalog_id as CatalogId, 
                    s.static_value AS StaticValueKey, 
                    s.static_data AS StaticData, 
                    s.display_order as DisplayOrder, 
                    c.Catalog_Name as CatalogName, 
                    c.Catalog_Type as CatalogType,
                    c.CatalogTitle,
                    c.KeyTitle,
                    c.DataTitle
                FROM dbo.static_value s 
                JOIN dbo.static_value_cataglog c ON s.Catalog_id = c.Catalog_id
                WHERE c.Catalog_Name IN ('AboutUs', 'HeroBanners', 'Services', 'ContactInfo', 'Brand', 'Advertisements', 'PrivacyPolicy', 'TermsAndConditions', 'Testimonials', 'PremierBrands')
                ORDER BY s.display_order ASC;";

            var rows = await _db.QueryAsync<dynamic>(staticValuesSql);
            return rows.ToList();
        }

        public Task<IEnumerable<dynamic>> GetFeaturedCategoriesAsync()
        {
            const string categoriesSql = @"
                SELECT 
                    id AS Id, 
                    name AS Name, 
                    slug AS Slug, 
                    parent_id AS ParentId, 
                    depth AS Depth, 
                    imageUrl as Image, 
                    ActiveFlag AS ActiveFlag
                FROM dbo.Product_Categories
                WHERE depth = 0 AND ActiveFlag = 1
                ORDER BY name ASC;";

            return _db.QueryAsync<dynamic>(categoriesSql);
        }

        public Task<IEnumerable<dynamic>> GetFeaturedProductsAsync()
        {
            const string productsSql = @"
                SELECT TOP 8 
                    p.id AS Id, 
                    p.sku AS Sku, 
                    p.name AS Name, 
                    p.description AS Description, 
                    p.short_description AS ShortDescription,
                    p.category_id AS CategoryId, 
                    p.rate AS Rate, 
                    p.ActiveFlag,
                    p.is_featured AS IsFeatured,
                    c.name AS CompanyName,
                    (SELECT TOP 1 ImageName FROM ProductImages WHERE ProductId = p.id ORDER BY IsDefault DESC, CreatedAt ASC) AS DefaultImage
                FROM Products p
                LEFT JOIN Companies c ON p.company_id = c.id
                WHERE p.ActiveFlag = 1 AND (UPPER(p.status) = 'APPROVED' OR p.approve_fg = '1' OR p.status IS NULL)
                ORDER BY p.created_at DESC;";

            return _db.QueryAsync<dynamic>(productsSql);
        }
    }
}
