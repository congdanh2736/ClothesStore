using ClothesStore.Api.DTOs.Wishlist;

namespace ClothesStore.Api.Interface.Services
{
    public interface IWishlistService
    {
        Task<IEnumerable<WishlistDto>> GetAllAsync();
        Task<IEnumerable<WishlistDto>> GetByCustomerIdAsync(int customerId, string userId, bool isStaff);
        Task<(bool Success, string? Error, WishlistDto? Data)> CreateAsync(CreateWishlistDto dto, string userId, bool isStaff);
        Task<bool> DeleteAsync(int id, string userId, bool isStaff);
        Task<bool> DeleteByCustomerAndProductAsync(int customerId, int productId, string userId, bool isStaff);
        Task<(bool Success, string Message, bool IsWishlisted, WishlistDto? Data)> ToggleAsync(int customerId, int productId, string userId, bool isStaff);
        Task<bool> IsWishlistedAsync(int customerId, int productId, string userId, bool isStaff);
    }
}
