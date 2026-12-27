using Marketplace.Model.Models;
using Microsoft.AspNetCore.Http;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.CreditRequestService
{
    public interface ICreditRequestService
    {
        Task<CreditConfigDto> GetConfigAsync();
        Task<(bool Success, long RequestId, string Message)> SubmitAsync(long companyId, long? userId, int quantity, string? remarks, IFormFile? file);
        Task<(bool Success, int StatusCode, long ImageId, string? FileName, string? Message)> ReuploadReceiptAsync(long requestId, long companyId, long? userId, IFormFile? file);
        Task<IEnumerable<dynamic>> GetAllAsync();
        Task<(bool Success, int StatusCode, string Message)> ApproveAsync(long requestId, int? overrideQuantity, string adminEmail);
        Task<(bool Success, string Message)> SendIssueMailAsync(long requestId, string? subject, string? message, string? toEmail);
    }
}
