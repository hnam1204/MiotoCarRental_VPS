using Microsoft.AspNetCore.Http;

namespace MiotoCarRental.Helpers
{
    public static class FileUploadHelper
    {
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif"
        };

        private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

        public static async Task<(bool Success, string? RelativeUrl, string? ErrorMessage)> SaveImageAsync(
            IFormFile? file,
            string subFolder,
            string? webRootPath = null)
        {
            if (file == null || file.Length == 0)
            {
                return (false, null, "Chưa chọn tệp hình ảnh.");
            }

            if (file.Length > MaxFileSizeBytes)
            {
                return (false, null, "Dung lượng ảnh vượt quá giới hạn 5MB. Vui lòng chọn ảnh nhẹ hơn.");
            }

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            {
                return (false, null, "Chỉ hỗ trợ định dạng ảnh .jpg, .jpeg, .png, .webp hoặc .gif.");
            }

            var root = string.IsNullOrWhiteSpace(webRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : webRootPath;

            var safeSubFolder = string.IsNullOrWhiteSpace(subFolder) ? "general" : subFolder.Trim('/', '\\');
            var targetDir = Path.Combine(root, "uploads", safeSubFolder);
            Directory.CreateDirectory(targetDir);

            var fileName = $"{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
            var fullPath = Path.Combine(targetDir, fileName);

            await using (var stream = new FileStream(fullPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return (true, $"/uploads/{safeSubFolder}/{fileName}", null);
        }
    }
}
