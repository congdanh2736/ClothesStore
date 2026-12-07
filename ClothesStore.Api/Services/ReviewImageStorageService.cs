using ClothesStore.Api.Common;
using ClothesStore.Api.Interface.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;

namespace ClothesStore.Api.Services
{
    public sealed class ReviewImageStorageService : IReviewImageStorageService
    {
        private const long MaxFileSize = 5 * 1024 * 1024;
        private readonly IWebHostEnvironment _environment;

        public ReviewImageStorageService(IWebHostEnvironment environment) => _environment = environment;

        public async Task<IReadOnlyList<string>> UploadAsync(IReadOnlyList<IFormFile> files, CancellationToken cancellationToken = default)
        {
            if (files.Count is < 1 or > 3) throw new BusinessException("Mỗi lần tải lên cần từ 1 đến 3 ảnh.");
            var root = _environment.WebRootPath;
            if (string.IsNullOrWhiteSpace(root)) root = Path.Combine(_environment.ContentRootPath, "wwwroot");
            var directory = Path.Combine(root, "uploads", "reviews");
            Directory.CreateDirectory(directory);
            var urls = new List<string>(files.Count);

            foreach (var file in files)
            {
                if (file.Length is <= 0 or > MaxFileSize) throw new BusinessException("Ảnh phải có dung lượng tối đa 5 MB.");
                var extension = await DetectImageExtensionAsync(file, cancellationToken);
                var fileName = $"{Guid.NewGuid():N}{extension}";
                await using var output = File.Create(Path.Combine(directory, fileName));
                await file.CopyToAsync(output, cancellationToken);
                urls.Add($"/uploads/reviews/{fileName}");
            }
            return urls;
        }

        private static async Task<string> DetectImageExtensionAsync(IFormFile file, CancellationToken cancellationToken)
        {
            var buffer = new byte[12];
            await using var stream = file.OpenReadStream();
            var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (read >= 3 && buffer[0] == 0xFF && buffer[1] == 0xD8 && buffer[2] == 0xFF) return ".jpg";
            if (read >= 8 && buffer.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return ".png";
            if (read >= 12 && buffer[0] == 'R' && buffer[1] == 'I' && buffer[2] == 'F' && buffer[3] == 'F'
                && buffer[8] == 'W' && buffer[9] == 'E' && buffer[10] == 'B' && buffer[11] == 'P') return ".webp";
            throw new BusinessException("Chỉ chấp nhận ảnh JPEG, PNG hoặc WebP hợp lệ.");
        }
    }
}
