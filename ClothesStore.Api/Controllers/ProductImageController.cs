// [THÊM] dùng cho [Authorize] (phân quyền)
using Microsoft.AspNetCore.Authorization;
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.ProductImage;
using ClothesStore.Api.Interface.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClothesStore.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductImageController : ControllerBase
    {
        private const long MaxImageFileSize = 5 * 1024 * 1024;
        private const int MaxImagesPerUpload = 5;

        private readonly IProductImageService _service;
        private readonly IWebHostEnvironment _environment;

        public ProductImageController(IProductImageService service, IWebHostEnvironment environment)
        {
            _service = service;
            _environment = environment;
        }


        [HttpGet]
        public async Task<ActionResult<List<ProductImageDto>>> GetAll()
        {
            var ProductImage = await _service.GetAllAsync();
            return Ok(ProductImage);
        }


        [HttpGet("{id}")]
        public async Task<ActionResult<ProductImageDto>> GetById(int id)
        {
            var ProductImage = await _service.GetByIdAsync(id);
            if (ProductImage == null)
                return NotFound(new { message = "không tìm thấy ảnh của sản phẩm" });

            return Ok(ProductImage);
        }

        // [THÊM] Phân quyền: chỉ Admin/Employee (trước đây ai cũng gọi được)
        [Authorize(Roles = RoleGroups.Staff)]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateProductImageDto dto)
        {
            var (success, error, data) = await _service.CreateAsync(dto);
            if (!success)
                return BadRequest(new { message = error });

            return CreatedAtAction(nameof(GetById), new { id = data!.ImageId }, data);
        }

        // [THÊM] Tải ảnh sản phẩm trực tiếp từ máy lên wwwroot/uploads/products/
        [Authorize(Roles = RoleGroups.Staff)]
        [HttpPost("product/{productId:int}/upload")]
        [RequestSizeLimit(26_000_000)]
        public async Task<IActionResult> Upload(int productId, [FromForm] List<IFormFile> files, CancellationToken cancellationToken)
        {
            if (productId <= 0)
                return BadRequest(new { message = "Mã sản phẩm không hợp lệ." });
            if (files == null || files.Count == 0)
                return BadRequest(new { message = "Vui lòng chọn ít nhất 1 ảnh để tải lên." });
            if (files.Count > MaxImagesPerUpload)
                return BadRequest(new { message = $"Mỗi lần chỉ được tải tối đa {MaxImagesPerUpload} ảnh." });

            var validated = new List<(IFormFile File, string Extension)>(files.Count);
            foreach (var file in files)
            {
                if (file.Length is <= 0 or > MaxImageFileSize)
                    return BadRequest(new { message = "Mỗi ảnh phải có dung lượng tối đa 5 MB." });

                var extension = await DetectImageExtensionAsync(file, cancellationToken);
                if (extension == null)
                    return BadRequest(new { message = "Chỉ chấp nhận ảnh JPEG, PNG hoặc WebP hợp lệ." });

                validated.Add((file, extension));
            }

            var root = string.IsNullOrWhiteSpace(_environment.WebRootPath)
                ? Path.Combine(_environment.ContentRootPath, "wwwroot")
                : _environment.WebRootPath;
            var directory = Path.Combine(root, "uploads", "products");
            Directory.CreateDirectory(directory);

            var created = new List<ProductImageDto>(validated.Count);
            foreach (var (file, extension) in validated)
            {
                var fileName = $"{Guid.NewGuid():N}{extension}";
                var fullPath = Path.Combine(directory, fileName);

                try
                {
                    await using (var output = System.IO.File.Create(fullPath))
                    {
                        await file.CopyToAsync(output, cancellationToken);
                    }

                    var (success, error, data) = await _service.CreateAsync(new CreateProductImageDto
                    {
                        ProductId = productId,
                        ImageUrl = $"/uploads/products/{fileName}"
                    });

                    if (!success)
                    {
                        if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
                        return BadRequest(new { message = error });
                    }

                    created.Add(data!);
                }
                catch
                {
                    if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
                    throw;
                }
            }

            return Ok(created);
        }

        private static async Task<string?> DetectImageExtensionAsync(IFormFile file, CancellationToken cancellationToken)
        {
            var buffer = new byte[12];
            await using var stream = file.OpenReadStream();
            var read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (read >= 3 && buffer[0] == 0xFF && buffer[1] == 0xD8 && buffer[2] == 0xFF) return ".jpg";
            if (read >= 8 && buffer.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return ".png";
            if (read >= 12 && buffer[0] == 'R' && buffer[1] == 'I' && buffer[2] == 'F' && buffer[3] == 'F'
                && buffer[8] == 'W' && buffer[9] == 'E' && buffer[10] == 'B' && buffer[11] == 'P') return ".webp";
            return null;
        }


        // [THÊM] Phân quyền: chỉ Admin/Employee (trước đây ai cũng gọi được)
        [Authorize(Roles = RoleGroups.Staff)]


        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateProductImageDto dto)
        {
            var (success, error) = await _service.UpdateAsync(id, dto);
            if (!success)
                return BadRequest(new { message = error });

            return NoContent();
        }

        // [THÊM] Phân quyền: chỉ Admin/Employee (trước đây ai cũng gọi được)
        [Authorize(Roles = RoleGroups.Staff)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var ProductImage = await _service.DeleteAsync(id);
            if (!ProductImage)
                return NotFound(new { message = "không tìm thấy ảnh của sản phẩm" });

            return NoContent();
        }

    }
}