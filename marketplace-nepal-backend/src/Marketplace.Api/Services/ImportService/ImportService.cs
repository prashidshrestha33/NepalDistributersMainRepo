using Marketpalce.Repository.Repositories.ImportRepo;
using Marketpalce.Repository.Repositories.ProductRepo;
using Marketplace.Model.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Marketplace.Api.Services.ImportService
{
    public class ImportService : IImportService
    {
        private readonly ILogger<ImportService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private static readonly ConcurrentDictionary<Guid, ImportJobInfo> Jobs = new();

        public ImportService(ILogger<ImportService> logger, IServiceScopeFactory scopeFactory)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
        }

        public async Task<(bool Success, Guid JobId, string? Error)> StartProductImportAsync(IFormFile? file, string createdBy, int? companyId)
        {
            if (file == null || file.Length == 0)
                return (false, Guid.Empty, "No file uploaded");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext != ".csv" && ext != ".xlsx" && ext != ".xls")
                return (false, Guid.Empty, "Only CSV and Excel files are supported (.csv, .xlsx, .xls)");

            var jobId = Guid.NewGuid();
            var tempFile = Path.Combine(Path.GetTempPath(), $"{jobId}{ext}");
            await using (var fs = File.Create(tempFile))
            {
                await file.CopyToAsync(fs);
            }

            var job = new ImportJobInfo
            {
                Id = jobId,
                FileName = file.FileName,
                CreatedAt = DateTimeOffset.UtcNow,
                Status = ImportStatus.Queued,
                Errors = new ConcurrentQueue<string>(),
                Total = 0,
                Processed = 0
            };
            Jobs[jobId] = job;

            _ = Task.Run(async () =>
            {
                job.Status = ImportStatus.Running;
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var productRepo = scope.ServiceProvider.GetRequiredService<IProductRepository>();
                    var importRepo = scope.ServiceProvider.GetRequiredService<IImportRepository>();
                    if (ext == ".csv")
                    {
                        await ProcessCsvAsync(tempFile, job, productRepo, importRepo, createdBy, companyId);
                    }
                    else
                    {
                        job.Errors.Enqueue("Excel import not implemented yet.");
                        job.Status = ImportStatus.Failed;
                    }

                    if (job.Status != ImportStatus.Failed)
                        job.Status = ImportStatus.Completed;
                }
                catch (Exception ex)
                {
                    job.Errors.Enqueue($"Unhandled exception: {ex.Message}");
                    _logger.LogError(ex, "Import job {JobId} failed", jobId);
                    job.Status = ImportStatus.Failed;
                }
                finally
                {
                    job.CompletedAt = DateTimeOffset.UtcNow;
                    try { File.Delete(tempFile); } catch { }
                }
            });

            return (true, jobId, null);
        }

        public object? GetJobStatus(Guid id)
        {
            if (!Jobs.TryGetValue(id, out var job)) return null;
            return new
            {
                job.Id,
                job.FileName,
                Status = job.Status.ToString(),
                job.Total,
                job.Processed,
                Errors = job.Errors.ToArray(),
                job.CreatedAt,
                job.CompletedAt
            };
        }

        private async Task ProcessCsvAsync(
            string filePath,
            ImportJobInfo job,
            IProductRepository productRepo,
            IImportRepository importRepo,
            string createdBy,
            int? companyId)
        {
            int total = 0;
            using (var srCount = new StreamReader(filePath))
            {
                while (await srCount.ReadLineAsync() != null) total++;
            }
            if (total > 0) total--;
            job.Total = total;

            using var sr = new StreamReader(filePath);
            var headerLine = await sr.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(headerLine))
            {
                job.Errors.Enqueue("Empty CSV or missing header.");
                job.Status = ImportStatus.Failed;
                return;
            }

            var headers = ParseCsvLine(headerLine).Select(h => h.Trim().ToLowerInvariant()).ToArray();
            string? line;
            int lineNumber = 1;
            while ((line = await sr.ReadLineAsync()) != null)
            {
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line))
                {
                    job.Processed++;
                    continue;
                }

                try
                {
                    var fields = ParseCsvLine(line);
                    var record = await MapFieldsAsync(headers, fields, createdBy, importRepo, job, lineNumber, companyId);
                    if (record == null)
                    {
                        job.Errors.Enqueue($"Line {lineNumber}: missing required fields.");
                    }
                    else
                    {
                        await productRepo.CreateAsync(record);
                        job.Processed++;
                    }
                }
                catch (Exception ex)
                {
                    job.Errors.Enqueue($"Line {lineNumber} error: {ex.Message}");
                }
            }
        }

        private async Task<ProductModel?> MapFieldsAsync(
            string[] headers,
            IList<string> fields,
            string createdBy,
            IImportRepository importRepo,
            ImportJobInfo job,
            int lineNumber,
            int? companyId)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Length && i < fields.Count; i++)
                dict[headers[i]] = i < fields.Count ? fields[i] : string.Empty;

            if (!dict.TryGetValue("name", out var name) || string.IsNullOrWhiteSpace(name))
                return null;

            var product = new ProductModel
            {
                CompanyId = companyId,
                Sku = $"SKU-{name.Replace(" ", "-")}",
                Name = name,
                Description = dict.GetValueOrDefault("details"),
                CategoryId = 0,
                BrandId = 0,
                ManufacturerId = 0,
                Rate = decimal.TryParse(dict.GetValueOrDefault("rate"), out var r) ? r : 0,
                HsCode = dict.GetValueOrDefault("hs code") ?? "",
                Status = "Pending",
                IsFeatured = true,
                SeoTitle = name,
                SeoDescription = GenerateSeoDescription(dict.GetValueOrDefault("description")),
                CreatedBy = createdBy,
                CreatedAt = dict.GetValueOrDefault("created_at") != null
                    ? DateTime.Parse(dict.GetValueOrDefault("created_at")!)
                    : DateTime.UtcNow,
                UpdatedAt = null
            };

            var catVal = dict.GetValueOrDefault("category");
            if (!string.IsNullOrWhiteSpace(catVal))
            {
                product.CategoryId = int.TryParse(catVal, out var cid)
                    ? cid
                    : await importRepo.ResolveCategoryIdByNameAsync(catVal);
            }

            var brandVal = dict.GetValueOrDefault("brand");
            if (!string.IsNullOrWhiteSpace(brandVal))
            {
                product.BrandId = int.TryParse(brandVal, out var bid)
                    ? bid
                    : await importRepo.ResolveStaticValueIdAsync("Brand", brandVal);
            }

            var manufactureVal = dict.GetValueOrDefault("manufacture");
            if (!string.IsNullOrWhiteSpace(manufactureVal))
            {
                product.ManufacturerId = int.TryParse(manufactureVal, out var mid)
                    ? mid
                    : await importRepo.ResolveStaticValueIdAsync("Manufacture", manufactureVal);
            }

            var tempImageName = dict.GetValueOrDefault("imagename")?.Trim().Replace("\"", "");
            if (!string.IsNullOrWhiteSpace(tempImageName))
            {
                var tempFilePath = Path.Combine(Directory.GetCurrentDirectory(), tempImageName);
                if (File.Exists(tempFilePath))
                {
                    try
                    {
                        var extension = Path.GetExtension(tempImageName).ToLowerInvariant();
                        if (string.IsNullOrEmpty(extension)) extension = ".png";

                        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                        if (!allowedExtensions.Contains(extension))
                        {
                            job.Errors.Enqueue($"Line {lineNumber}: Unsupported image type for {tempImageName}");
                        }
                        else
                        {
                            var newFileName = $"{Guid.NewGuid():N}{extension}";
                            var destDir = Path.Combine(Directory.GetCurrentDirectory(), "UploadedImages");
                            if (!Directory.Exists(destDir)) Directory.CreateDirectory(destDir);
                            File.Move(tempFilePath, Path.Combine(destDir, newFileName));
                        }
                    }
                    catch (Exception ex)
                    {
                        job.Errors.Enqueue($"Line {lineNumber}: Failed to move image {tempImageName}: {ex.Message}");
                    }
                }
                else
                {
                    job.Errors.Enqueue($"Line {lineNumber}: Image file not found in temp: {tempImageName}");
                }
            }

            return product;
        }

        private static string GenerateSeoDescription(string? description, int maxLength = 100)
        {
            if (string.IsNullOrWhiteSpace(description))
                return "";
            int sentenceEnd = description.IndexOfAny(new[] { '.', '!', '?' });
            if (sentenceEnd > 0 && sentenceEnd + 1 <= maxLength)
                return description.Substring(0, sentenceEnd + 1).Trim();

            return description.Length > maxLength
                ? description.Substring(0, maxLength).Trim() + "..."
                : description.Trim();
        }

        private static List<string> ParseCsvLine(string line)
        {
            var result = new List<string>();
            if (line == null) return result;
            int i = 0;
            while (i < line.Length)
            {
                if (line[i] == '"')
                {
                    i++;
                    var sb = new StringBuilder();
                    while (i < line.Length && line[i] != '"')
                        sb.Append(line[i++]);
                    i += 2;
                    result.Add(sb.ToString());
                }
                else
                {
                    var start = i;
                    while (i < line.Length && line[i] != ',') i++;
                    result.Add(line[start..i]);
                    i++;
                }
            }
            return result;
        }

        private class ImportJobInfo
        {
            public Guid Id { get; set; }
            public string FileName { get; set; } = "";
            public ImportStatus Status { get; set; }
            public int Total { get; set; }
            public int Processed { get; set; }
            public ConcurrentQueue<string> Errors { get; set; } = new();
            public DateTimeOffset CreatedAt { get; set; }
            public DateTimeOffset? CompletedAt { get; set; }
        }

        private enum ImportStatus
        {
            Queued,
            Running,
            Completed,
            Failed
        }
    }
}
