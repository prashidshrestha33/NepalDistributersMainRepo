using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.ImportRepo
{
    public interface IImportRepository
    {
        Task<int> ResolveCategoryIdByNameAsync(string name);
        Task<int> ResolveStaticValueIdAsync(string catalogName, string value);
    }
}
