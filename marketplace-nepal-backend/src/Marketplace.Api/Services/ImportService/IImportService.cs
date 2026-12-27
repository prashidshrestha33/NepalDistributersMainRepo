using Microsoft.AspNetCore.Http;
using System;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.ImportService
{
    public interface IImportService
    {
        Task<(bool Success, Guid JobId, string? Error)> StartProductImportAsync(IFormFile? file, string createdBy, int? companyId);
        object? GetJobStatus(Guid id);
    }
}
