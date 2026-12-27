using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CompanyFileController : ControllerBase
    {
        private static readonly HashSet<string> AllowedFolders = new(StringComparer.OrdinalIgnoreCase)
        {
            "UploadedImages",
            "ComponeyDetails",
            "ProductImages",
            "FeedbackImages",
            "Uploads"
        };

        [HttpGet]
        [AllowAnonymous]
        public IActionResult GetFile([FromQuery] string fileName, [FromQuery] string? path = null)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return BadRequest(new { error = "File name is required." });

            var safeFileName = Path.GetFileName(fileName);
            if (!string.Equals(safeFileName, fileName, StringComparison.Ordinal))
                return BadRequest(new { error = "Invalid file name." });

            var folder = string.IsNullOrWhiteSpace(path) ? "UploadedImages" : path.Trim();
            if (!AllowedFolders.Contains(folder))
                return BadRequest(new { error = "Invalid folder." });

            var rootDir = Path.GetFullPath(Directory.GetCurrentDirectory());
            var basePath = Path.GetFullPath(Path.Combine(rootDir, folder));
            var fullPath = Path.GetFullPath(Path.Combine(basePath, safeFileName));

            if (!fullPath.StartsWith(basePath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { error = "Invalid file path." });

            if (!System.IO.File.Exists(fullPath) && string.IsNullOrWhiteSpace(path))
            {
                var compPath = Path.GetFullPath(Path.Combine(rootDir, "ComponeyDetails", safeFileName));
                if (System.IO.File.Exists(compPath))
                    fullPath = compPath;
            }

            if (!System.IO.File.Exists(fullPath))
                return NotFound();

            var ext = Path.GetExtension(fullPath).ToLowerInvariant();
            var contentType = ext switch
            {
                ".pdf" => "application/pdf",
                ".jpg" => "image/jpeg",
                ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                _ => "application/octet-stream"
            };

            return PhysicalFile(fullPath, contentType);
        }
    }

}
