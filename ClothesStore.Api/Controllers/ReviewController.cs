// [THÊM] dùng cho [Authorize] (phân quyền)
using Microsoft.AspNetCore.Authorization;
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.Review;
using ClothesStore.Api.Interface.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ClothesStore.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ReviewController : ControllerBase
    {
        private readonly IReviewService _service;
        private readonly IReviewImageStorageService _imageStorage;

        public ReviewController(IReviewService service, IReviewImageStorageService imageStorage)
        {
            _service = service;
            _imageStorage = imageStorage;
        }

        [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
        [HttpPost("images")]
        [RequestSizeLimit(16_000_000)]
        public async Task<IActionResult> UploadImages([FromForm] List<IFormFile> files, CancellationToken cancellationToken)
            => Ok(new { imageUrls = await _imageStorage.UploadAsync(files, cancellationToken) });

        // Lấy tất cả đánh giá
        [Authorize(Roles = RoleGroups.Staff)]
        [HttpGet]
        public async Task<IActionResult> GetAll()
            => Ok(await _service.GetAllAsync());

        [Authorize(Roles = RoleGroups.Staff)]
        [HttpDelete("admin/{id:int}")]
        public async Task<IActionResult> DeleteForAdmin(int id)
            => await _service.DeleteAsync(id) ? NoContent() : NotFound();

        [Authorize(Roles = RoleGroups.Staff)]
        [HttpPatch("admin/{id:int}/visibility")]
        public async Task<IActionResult> SetVisibility(int id, [FromQuery] bool isHidden)
            => await _service.SetHiddenAsync(id, isHidden) ? NoContent() : NotFound();

        // Lấy đánh giá theo Id
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var review = await _service.GetVisibleByIdAsync(id, CurrentUserId, IsStaff());
            return review is null ? NotFound() : Ok(review);
        }

        // Lấy danh sách đánh giá theo ProductId
        [HttpGet("product/{productId}")]
        public async Task<IActionResult> GetByProductId(int productId)
            => Ok(await _service.GetByProductIdAsync(productId));

        // Lấy tóm tắt thống kê đánh giá của sản phẩm (sao TB, tổng đánh giá, phân bố sao)
        [HttpGet("product/{productId}/summary")]
        public async Task<IActionResult> GetProductReviewSummary(int productId)
            => Ok(await _service.GetProductReviewSummaryAsync(productId));

        // Lấy danh sách đánh giá theo CustomerId
        [HttpGet("customer/{customerId}")]
        [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
        public async Task<IActionResult> GetByCustomerId(int customerId)
            => Ok(await _service.GetByCustomerIdAsync(customerId, CurrentUserId, IsStaff()));

        // Tạo đánh giá mới
        [HttpPost]
        [Authorize(Roles = RoleGroups.Customer)]
        public async Task<IActionResult> Create([FromBody] CreateReviewDto dto)
        {
            var (success, error, data) = await _service.CreateForUserAsync(dto, CurrentUserId);
            if (!success) return BadRequest(new { message = error });
            return CreatedAtAction(nameof(GetById), new { id = data!.Id }, data);
        }

        // Cập nhật đánh giá
        // [THÊM] Phân quyền: phải đăng nhập (Customer/Admin/Employee) mới viết/sửa/xóa đánh giá
        [Authorize(Roles = RoleGroups.Customer)]
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateReviewDto dto)
        {
            var (success, error) = await _service.UpdateForUserAsync(id, dto, CurrentUserId);
            if (success) return NoContent();
            return error == "Không tìm thấy đánh giá."
                ? NotFound(new { message = error })
                : BadRequest(new { message = error });
        }

        // Xóa đánh giá
        // [THÊM] Phân quyền: phải đăng nhập (Customer/Admin/Employee) mới viết/sửa/xóa đánh giá
        [Authorize(Roles = RoleGroups.Customer)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
            => await _service.DeleteForUserAsync(id, CurrentUserId) ? NoContent() : NotFound();

        private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        private bool IsStaff() => User.IsInRole(nameof(AppRole.Admin)) || User.IsInRole(nameof(AppRole.Employee));
    }
}
