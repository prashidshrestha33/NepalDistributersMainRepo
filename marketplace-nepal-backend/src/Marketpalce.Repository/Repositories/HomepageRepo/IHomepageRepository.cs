using System.Collections.Generic;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.HomepageRepo
{
    public interface IHomepageRepository
    {
        Task<List<dynamic>> GetStaticValuesAsync();
        Task<IEnumerable<dynamic>> GetFeaturedCategoriesAsync();
        Task<IEnumerable<dynamic>> GetFeaturedProductsAsync();
    }
}
