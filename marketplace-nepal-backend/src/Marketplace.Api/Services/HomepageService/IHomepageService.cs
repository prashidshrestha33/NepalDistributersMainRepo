using System.Threading.Tasks;

namespace Marketplace.Api.Services.HomepageService
{
    public interface IHomepageService
    {
        Task<object> GetHomepageDataAsync();
    }
}
