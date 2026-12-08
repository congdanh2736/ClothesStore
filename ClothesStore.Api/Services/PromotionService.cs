using AutoMapper;
using ClothesStore.Api.Common; // [THÊM] dùng BusinessException
using ClothesStore.Api.Data;
using ClothesStore.Api.DTOs.Promotion;
using ClothesStore.Api.Interface.Repositories;
using ClothesStore.Api.Interface.Services;
using ClothesStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Api.Services;

public class PromotionService : IPromotionService
{
    private readonly IPromotionRepository _repository;
    private readonly ApplicationDbContext _context;
    private readonly IMapper _mapper;

    public PromotionService(IPromotionRepository repository, ApplicationDbContext context, IMapper mapper)
    {
        _repository = repository;
        _context = context;
        _mapper = mapper;
    }

    public async Task<IEnumerable<PromotionDto>> GetAllAsync()
        => _mapper.Map<IEnumerable<PromotionDto>>(await _repository.GetAllAsync());

    public async Task<PromotionDto?> GetByIdAsync(int id)
    {
        var promotion = await _repository.GetByIdAsync(id);
        return promotion is null ? null : _mapper.Map<PromotionDto>(promotion);
    }

    public async Task<(bool Success, string? Error, PromotionDto? Data)> CreateAsync(CreatePromotionRequest request)
    {
        var (valid, validationError, code) = ValidateAndNormalize(request.Code, request.DiscountValue, request.StartDate, request.EndDate);
        if (!valid)
            return (false, validationError, null);

        if (await _context.Promotions.AnyAsync(promotion => promotion.Code.ToUpper() == code))
            return (false, "Mã khuyến mãi đã tồn tại.", null);

        var promotion = _mapper.Map<Promotion>(request);
        promotion.Code = code;
        await _repository.AddAsync(promotion);
        return (true, null, _mapper.Map<PromotionDto>(promotion));
    }

    public async Task<(bool Success, string? Error)> UpdateAsync(int id, UpdatePromotionRequest request)
    {
        var (valid, validationError, code) = ValidateAndNormalize(request.Code, request.DiscountValue, request.StartDate, request.EndDate);
        if (!valid)
            return (false, validationError);

        var promotion = await _repository.GetByIdWithDetailsAsync(id);
        if (promotion is null)
            return (false, "Không tìm thấy khuyến mãi.");

        if (promotion.Orders.Any()
            && (!string.Equals(promotion.Code, code, StringComparison.OrdinalIgnoreCase)
                || promotion.DiscountValue != request.DiscountValue))
        {
            return (false, "Mã khuyến mãi đã được dùng cho đơn hàng, không thể đổi mã hoặc mức giảm giá. Bạn chỉ có thể cập nhật thời gian hiệu lực.");
        }

        if (await _context.Promotions.AnyAsync(item => item.Id != id && item.Code.ToUpper() == code))
            return (false, "Mã khuyến mãi đã tồn tại.");

        _mapper.Map(request, promotion);
        promotion.Code = code;
        await _repository.UpdateAsync(promotion);
        return (true, null);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var promotion = await _repository.GetByIdWithDetailsAsync(id);
        // [SỬA] tách điều kiện: trước đây mã đã dùng cho đơn cũng trả false -> controller báo 404 "không tìm thấy" (sai)
        if (promotion is null)
            return false;

        // [THÊM] Mã đã được áp dụng cho đơn hàng thì không xóa (giữ lịch sử); có thể sửa EndDate để ngừng áp dụng
        if (promotion.Orders.Any())
            throw new BusinessException("Mã khuyến mãi đã được dùng cho đơn hàng, không thể xóa. Hãy cập nhật ngày kết thúc để ngừng áp dụng.");

        await _repository.DeleteAsync(promotion);
        return true;
    }

    private static (bool Valid, string? Error, string Code) ValidateAndNormalize(
        string? rawCode, decimal discountValue, DateTime startDate, DateTime endDate)
    {
        if (discountValue <= 0)
            return (false, "Giá trị giảm phải lớn hơn 0.", string.Empty);

        if (endDate <= startDate)
            return (false, "Ngày kết thúc phải sau ngày bắt đầu.", string.Empty);

        var code = (rawCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code))
            return (false, "Mã khuyến mãi là bắt buộc.", string.Empty);

        if (code.Length > 50)
            return (false, "Mã khuyến mãi không quá 50 ký tự.", string.Empty);

        if (code.Any(char.IsWhiteSpace))
            return (false, "Mã khuyến mãi không được chứa khoảng trắng.", string.Empty);

        return (true, null, code);
    }
}
