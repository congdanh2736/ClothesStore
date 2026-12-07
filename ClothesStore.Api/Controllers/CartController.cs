// [THÊM] dùng cho [Authorize] (phân quyền)
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.Cart;
using ClothesStore.Api.Interface.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClothesStore.Api.Controllers
{
    [ApiController]
    [Route("api/carts")]
    // [THÊM] Phân quyền: bắt buộc đăng nhập (trước đây không cần token)
    [Authorize(Roles = RoleGroups.Customer + "," + RoleGroups.Staff)]
    public class CartController : ControllerBase
    {
        private readonly ICartService _cartService;

        public CartController(ICartService cartService)
        {
            _cartService = cartService;
        }

        [HttpGet("{customerId}")]
        public async Task<IActionResult> GetCart(int customerId)
        {
            var cart = await _cartService.GetCartByCustomerAsync(customerId, GetCurrentUserId(), IsStaff());
            if (cart == null)
            {
                return NotFound(new { Message = "Giỏ hàng trống." });
            }
            return Ok(new { Success = true, Data = cart });
        }

        [HttpPost("items")]
        public async Task<IActionResult> AddItemToCart([FromBody] AddToCartRequestDto request)
        {
            var result = await _cartService.AddItemToCartAsync(request, GetCurrentUserId(), IsStaff());
            return Ok(new { Message = "Thêm sản phẩm vào giỏ hàng thành công.", Data = result });
        }

        [HttpPut("items")]
        public async Task<IActionResult> UpdateItemQuantity([FromBody] UpdateCartItemRequestDto request)
        {
            var result = await _cartService.UpdateCartItemQuantityAsync(request, GetCurrentUserId(), IsStaff());
            return Ok(new { Message = "Cập nhật số lượng thành công.", Data = result });
        }

        [HttpDelete("items/{cartItemId}")]
        public async Task<IActionResult> RemoveItem(int cartItemId)
        {
            var success = await _cartService.RemoveItemFromCartAsync(cartItemId, GetCurrentUserId(), IsStaff());
            if (!success)
            {
                return NotFound(new { Message = "Không tìm thấy sản phẩm cần xóa." });
            }
            return Ok(new { Message = "Đã xóa sản phẩm khỏi giỏ hàng." });
        }

        [HttpDelete("{customerId}/clear")]
        public async Task<IActionResult> ClearCart(int customerId)
        {
            var success = await _cartService.ClearCartAsync(customerId, GetCurrentUserId(), IsStaff());
            if (!success)
            {
                return NotFound(new { Message = "Không tìm thấy giỏ hàng của khách hàng." });
            }
            return Ok(new { Message = "Đã xóa toàn bộ sản phẩm khỏi giỏ hàng." });
        }

        private string GetCurrentUserId()
            => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        private bool IsStaff()
            => User.IsInRole(AppRole.Admin.ToString()) || User.IsInRole(AppRole.Employee.ToString());
    }
}
