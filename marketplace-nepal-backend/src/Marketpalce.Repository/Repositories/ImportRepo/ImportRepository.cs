using Dapper;
using System.Data;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.ImportRepo
{
    public class ImportRepository : IImportRepository
    {
        private readonly IDbConnection _db;

        public ImportRepository(IDbConnection db)
        {
            _db = db;
        }

        public async Task<int> ResolveCategoryIdByNameAsync(string name)
        {
            try
            {
                var catId = await _db.QueryFirstOrDefaultAsync<long?>(
                    "SELECT TOP 1 id FROM dbo.Product_Categories WHERE LOWER(name) = LOWER(@Name);",
                    new { Name = name.Trim() });
                return (int)(catId ?? 0);
            }
            catch
            {
                return 0;
            }
        }

        public async Task<int> ResolveStaticValueIdAsync(string catalogName, string value)
        {
            try
            {
                var id = await _db.QueryFirstOrDefaultAsync<long?>(@"
                    SELECT TOP 1 s.static_id
                    FROM dbo.static_value s
                    INNER JOIN dbo.static_value_cataglog c ON s.Catalog_id = c.Catalog_id
                    WHERE LOWER(c.Catalog_Name) = LOWER(@CatalogName)
                      AND LOWER(s.static_value) = LOWER(@Value);",
                    new { CatalogName = catalogName, Value = value.Trim() });
                return (int)(id ?? 0);
            }
            catch
            {
                return 0;
            }
        }
    }
}
