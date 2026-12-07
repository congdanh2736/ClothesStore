using ClothesStore.Api.DTOs.Review;
using ClothesStore.Api.Interface.Services.Base;

namespace ClothesStore.Api.Interface.Services
{
    public interface IReviewService : IService<ReviewDto, CreateReviewDto, UpdateReviewDto>
    {
        Task<IEnumerable<ReviewDto>> GetByProductIdAsync(int productId);
        Task<IEnumerable<ReviewDto>> GetByCustomerIdAsync(int customerId);
        Task<ReviewSummaryDto> GetProductReviewSummaryAsync(int productId);
        Task<bool> CanCustomerReviewProductAsync(int customerId, int productId);
        Task<bool> SetHiddenAsync(int id, bool isHidden);
        Task<ReviewDto?> GetVisibleByIdAsync(int id, string userId, bool isStaff);
        Task<IEnumerable<ReviewDto>> GetByCustomerIdAsync(int customerId, string userId, bool isStaff);
        Task<(bool Success, string? Error, ReviewDto? Data)> CreateForUserAsync(CreateReviewDto dto, string userId);
        Task<(bool Success, string? Error)> UpdateForUserAsync(int id, UpdateReviewDto dto, string userId);
        Task<bool> DeleteForUserAsync(int id, string userId);
    }
}
