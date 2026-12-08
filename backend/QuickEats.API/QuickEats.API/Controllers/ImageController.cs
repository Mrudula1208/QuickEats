using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace QuickEats.API.Controllers
{
    /// <summary>
    /// Image uploads for restaurants, menu items and profile pictures.
    /// </summary>
    [Tags("Images")]
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ImageController : ControllerBase
    {
        private readonly IWebHostEnvironment _env;

        public ImageController(IWebHostEnvironment env)
        {
            _env = env;
        }

        // Max file size: 5 MB (6 MB multipart ceiling allows form metadata alongside a 5 MB file)
        private const long MaxFileSize = 5 * 1024 * 1024;
        private const long MultipartCeiling = 6 * 1024 * 1024;

        private static readonly Dictionary<string, string> ExtensionToMime = new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".webp"] = "image/webp",
            [".gif"] = "image/gif"
        };

        /// <summary>
        /// Uploads an image and returns its public URL.
        /// </summary>
        /// <remarks>
        /// Allowed categories: "restaurants", "menu", "profile".
        /// Max file size is 5 MB; allowed types are JPG, PNG, WebP and GIF.
        /// </remarks>
        /// <param name="category">Upload category (restaurants, menu or profile).</param>
        /// <param name="file">The image file to upload.</param>
        /// <returns>An object with the relative image URL in the "imageUrl" field.</returns>
        /// <response code="200">Returns the uploaded image URL.</response>
        /// <response code="400">Invalid category, missing file, wrong type or file too large.</response>
        [Authorize]
        [EnableRateLimiting("upload")]
        [RequestSizeLimit(MultipartCeiling)]
        [RequestFormLimits(MultipartBodyLengthLimit = MultipartCeiling)]
        [HttpPost("upload/{category}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> Upload(string category, IFormFile? file)
        {
            // Validate category
            if (category != "restaurants" && category != "menu" && category != "profile")
            {
                return BadRequest("Invalid category. Use: restaurants, menu, or profile.");
            }

            // Only Admins and Owners may upload restaurant or menu images;
            // any authenticated user may upload their own profile image.
            if ((category == "restaurants" || category == "menu") &&
                !User.IsInRole("Admin") && !User.IsInRole("Owner"))
            {
                return Forbid();
            }

            // Validate file exists
            if (file == null || file.Length <= 0)
            {
                return BadRequest("No file uploaded.");
            }

            // Validate file size
            if (file.Length > MaxFileSize)
            {
                return BadRequest("File size must be less than 5 MB.");
            }

            // Strict extension check (never preserve arbitrary client extensions)
            var extension = Path.GetExtension(file.FileName ?? string.Empty)?.ToLowerInvariant();
            if (string.IsNullOrEmpty(extension) || !ExtensionToMime.TryGetValue(extension, out var expectedMime))
            {
                return BadRequest("Only .jpg, .jpeg, .png, .webp, and .gif files are allowed.");
            }

            // Null-safe MIME check matching the extension
            var contentType = file.ContentType?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!string.Equals(contentType, expectedMime, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest("Uploaded file MIME type does not match its image extension.");
            }

            // Magic-byte signature check
            if (!HasValidImageSignature(file, extension))
            {
                return BadRequest("Invalid or corrupted image file signature.");
            }

            var webRootPath = !string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? _env.WebRootPath
                : Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");

            // Build upload path: wwwroot/uploads/{category}/
            var uploadsFolder = Path.Combine(webRootPath, "uploads", category);

            // Create folder if it doesn't exist
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            // Generate purely server-controlled GUID filename with validated extension
            var uniqueName = $"{Guid.NewGuid():N}{extension}";
            var filePath = Path.Combine(uploadsFolder, uniqueName);

            // Save file to disk
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var imageUrl = $"/uploads/{category}/{uniqueName}";

            return Ok(new { imageUrl });
        }

        private static bool HasValidImageSignature(IFormFile file, string normalizedExtension)
        {
            Span<byte> header = stackalloc byte[12];
            using var stream = file.OpenReadStream();
            int totalRead = 0;
            while (totalRead < header.Length)
            {
                int read = stream.Read(header.Slice(totalRead));
                if (read == 0)
                {
                    break;
                }
                totalRead += read;
            }

            return normalizedExtension switch
            {
                ".jpg" or ".jpeg" => totalRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".png" => totalRead >= 8 &&
                          header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                          header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
                ".gif" => totalRead >= 6 &&
                          header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38 &&
                          (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61,
                ".webp" => totalRead >= 12 &&
                           header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                           header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
                _ => false
            };
        }
    }
}
