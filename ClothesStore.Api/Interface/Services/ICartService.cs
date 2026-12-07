using ClothesStore.Api.DTOs.Cart;

namespace ClothesStore.Api.Interface.Services
{
    public interface ICartService
    {
        Task<CartResponseDto?> GetCartByCustomerAsync(int customerId, string userId, bool isStaff);
        Task<CartResponseDto> AddItemToCartAsync(AddToCartRequestDto request, string userId, bool isStaff);
        Task<CartResponseDto> UpdateCartItemQuantityAsync(UpdateCartItemRequestDto request, string userId, bool isStaff);
        Task<bool> RemoveItemFromCartAsync(int cartItemId, string userId, bool isStaff);
        Task<bool> ClearCartAsync(int customerId, string userId, bool isStaff);
    }
}
