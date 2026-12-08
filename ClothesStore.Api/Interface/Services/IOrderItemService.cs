using ClothesStore.Api.DTOs.OrderItem;
using ClothesStore.Api.Interface.Services.Base;

namespace ClothesStore.Api.Interface.Services;

public interface IOrderItemService : IService<OrderItemDTO, CreateOrderItemRequest, UpdateOrderItemRequest>
{
    Task<OrderItemDTO?> GetByIdAsync(int id, string userId, bool isStaff);
    Task<(bool Success, string? Error, OrderItemDTO? Data)> CreateAsync(CreateOrderItemRequest request, string userId, bool isStaff);
    Task<(bool Success, string? Error)> UpdateAsync(int id, UpdateOrderItemRequest request, string userId, bool isStaff);
    Task<bool> DeleteAsync(int id, string userId, bool isStaff);
}
