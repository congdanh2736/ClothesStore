// [THÊM] dùng cho [Authorize] (phân quyền)
using Microsoft.AspNetCore.Authorization;
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.Wishlist;
using ClothesStore.Api.Interface.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ClothesStore.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    // [THÊM] Phân quyền: bắt buộc đăng nhập (trước đây không cần token)
    [Authorize]
    public class WishlistController : ControllerBase
    {
        private readonly IWishlistService _service;

        public WishlistController(IWishlistService service) => _service = service;

        // Lấy tất cả wishlist
        [Authorize(Roles = RoleGroups.Staff)]
        [HttpGet]
        public async Task<IActionResult> GetAll()
            => Ok(await _service.GetAllAsync());

        // Lấy danh sách wishlist theo CustomerId
        [HttpGet("customer/{customerId}")]
        [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
        public async Task<IActionResult> GetByCustomerId(int customerId)
            => Ok(await _service.GetByCustomerIdAsync(customerId, GetCurrentUserId(), IsStaff()));

        // Kiểm tra xem sản phẩm đã có trong wishlist chưa
        [HttpGet("check")]
        [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
        public async Task<IActionResult> CheckWishlist([FromQuery] int customerId, [FromQuery] int productId)
        {
            var isWishlisted = await _service.IsWishlistedAsync(customerId, productId, GetCurrentUserId(), IsStaff());
            return Ok(new { IsWishlisted = isWishlisted });
        }

        // Bật/tắt trạng thái yêu thích (Toggle)
        [HttpPost("toggle")]
        [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
        public async Task<IActionResult> Toggle([FromQuery] int customerId, [FromQuery] int productId)
        {
            var (success, message, isWishlisted, data) = await _service.ToggleAsync(customerId, productId, GetCurrentUserId(), IsStaff());
            if (!success) return BadRequest(new { message });
            return Ok(new { message, isWishlisted, data });
        }

        // Thêm sản phẩm vào wishlist
        [HttpPost]
        [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
        public async Task<IActionResult> Create([FromBody] CreateWishlistDto dto)
        {
            var (success, error, data) = await _service.CreateAsync(dto, GetCurrentUserId(), IsStaff());
            if (!success) return BadRequest(new { message = error });
            return CreatedAtAction(nameof(GetAll), new { id = data!.Id }, data);
        }

        // Xóa sản phẩm khỏi wishlist theo Wishlist Id
        [HttpDelete("{id}")]
        [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
        public async Task<IActionResult> Delete(int id)
            => await _service.DeleteAsync(id, GetCurrentUserId(), IsStaff()) ? NoContent() : NotFound();

        // Xóa sản phẩm khỏi wishlist theo CustomerId và ProductId
        [HttpDelete("customer/{customerId}/product/{productId}")]
        [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
        public async Task<IActionResult> DeleteByCustomerAndProduct(int customerId, int productId)
            => await _service.DeleteByCustomerAndProductAsync(customerId, productId, GetCurrentUserId(), IsStaff()) ? NoContent() : NotFound();

        private string GetCurrentUserId()
            => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        private bool IsStaff()
            => User.IsInRole(AppRole.Admin.ToString()) || User.IsInRole(AppRole.Employee.ToString());
    }
}
