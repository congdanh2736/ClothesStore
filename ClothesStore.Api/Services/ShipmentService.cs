// [THÊM MỚI] File mới - toàn bộ nội dung file này là phần thêm.
// Mục đích: Service vận chuyển: tạo vận đơn, cập nhật trạng thái, giao thành công -> hoàn tất đơn
using AutoMapper;
using ClothesStore.Api.Common;
using ClothesStore.Api.Data;
using ClothesStore.Api.DTOs.Shipment;
using ClothesStore.Api.Interface.Repositories;
using ClothesStore.Api.Interface.Services;
using ClothesStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Api.Services
{
    /*
     * Vận chuyển (bảng Shipment):
     * - Tạo vận đơn : đơn phải Confirmed -> đơn chuyển Shipping
     * - Delivered   : gọi OrderService.CompleteAsync (thanh toán COD, cộng điểm, thống kê)
     * - Failed      : giao thất bại -> có thể giao lại (Shipping) hoặc hủy đơn (hoàn kho)
     */
    public class ShipmentService : IShipmentService
    {
        private readonly IShipmentRepository _repository;
        private readonly IOrderRepository _orderRepository;
        private readonly IOrderService _orderService;
        private readonly ApplicationDbContext _context;
        private readonly IMapper _mapper;

        public ShipmentService(
            IShipmentRepository repository,
            IOrderRepository orderRepository,
            IOrderService orderService,
            ApplicationDbContext context,
            IMapper mapper)
        {
            _repository = repository;
            _orderRepository = orderRepository;
            _orderService = orderService;
            _context = context;
            _mapper = mapper;
        }

        public async Task<IEnumerable<ShipmentDto>> GetAllAsync()
            => _mapper.Map<IEnumerable<ShipmentDto>>(await _repository.GetAllAsync());

        public async Task<ShipmentDto?> GetByIdAsync(int id, string userId = "", bool isStaff = true)
        {
            var shipment = await _repository.GetByIdWithDetailsAsync(id);
            if (shipment is null) return null;

            if (!isStaff)
            {
                var customer = await GetCustomerByUserIdOrThrowAsync(userId);
                if (shipment.Order is null || shipment.Order.CustomerId != customer.Id)
                    throw new ForbiddenException("Bạn không có quyền xem vận đơn này.");
            }

            return _mapper.Map<ShipmentDto>(shipment);
        }

        public async Task<ShipmentDto?> GetByOrderIdAsync(int orderId, string userId = "", bool isStaff = true)
        {
            if (!isStaff)
            {
                var customer = await GetCustomerByUserIdOrThrowAsync(userId);
                var order = await _orderRepository.GetByIdAsync(orderId);
                if (order is not null && order.CustomerId != customer.Id)
                    throw new ForbiddenException("Bạn không có quyền xem vận đơn của đơn hàng này.");
            }

            var shipment = await _repository.GetByOrderIdAsync(orderId);
            return shipment is null ? null : _mapper.Map<ShipmentDto>(shipment);
        }

        public async Task<ShipmentDto> CreateAsync(CreateShipmentDto dto)
        {
            var order = await _orderRepository.GetByIdAsync(dto.OrderId)
                ?? throw new NotFoundException("Không tìm thấy đơn hàng.");

            if (order.Status != OrderStatus.Confirmed)
                throw new BusinessException("Chỉ tạo vận đơn cho đơn hàng đã được xác nhận (Confirmed).");

            if (await _repository.GetByOrderIdAsync(dto.OrderId) is not null)
                throw new BusinessException("Đơn hàng này đã có vận đơn.");

            var shipment = new Shipment
            {
                OrderId = order.Id,
                Carrier = dto.Carrier.Trim(),
                TrackingNumber = NormalizeTrackingNumber(dto.TrackingNumber),
                ShippedDate = DateTime.UtcNow,
                Status = ShipmentStatus.Shipping
            };

            await _context.InTransactionAsync(async () =>
            {
                order.Status = OrderStatus.Shipping;
                await _repository.AddAsync(shipment);   // SaveChanges lưu luôn trạng thái đơn
            });

            return (await GetByIdAsync(shipment.Id))!;
        }

        public async Task<ShipmentDto> UpdateAsync(int id, UpdateShipmentDto dto)
        {
            var shipment = await _repository.GetByIdWithDetailsAsync(id)
                ?? throw new NotFoundException("Không tìm thấy vận đơn.");

            if (shipment.Status == ShipmentStatus.Delivered)
                throw new BusinessException("Vận đơn đã giao thành công, không thể sửa.");

            if (shipment.Order is not null && shipment.Order.Status != OrderStatus.Shipping)
                throw new BusinessException("Chỉ được sửa vận đơn khi đơn hàng đang ở trạng thái đang giao (Shipping).");

            shipment.Carrier = dto.Carrier.Trim();
            shipment.TrackingNumber = NormalizeTrackingNumber(dto.TrackingNumber);
            await _repository.UpdateAsync(shipment);

            return (await GetByIdAsync(id))!;
        }

        public async Task<ShipmentDto> UpdateStatusAsync(int id, UpdateShipmentStatusDto dto)
        {
            var status = NormalizeStatus(dto.Status)
                ?? throw new BusinessException($"Trạng thái vận chuyển phải là một trong: {string.Join(", ", ShipmentStatus.All)}.");

            var shipment = await _repository.GetByIdWithDetailsAsync(id)
                ?? throw new NotFoundException("Không tìm thấy vận đơn.");

            if (shipment.Status == ShipmentStatus.Delivered)
                throw new BusinessException("Vận đơn đã giao thành công, không thể đổi trạng thái.");

            if (shipment.Order is null || shipment.Order.Status != OrderStatus.Shipping)
                throw new BusinessException("Đơn hàng không ở trạng thái đang giao.");

            if (status == shipment.Status)
                return _mapper.Map<ShipmentDto>(shipment);

            await _context.InTransactionAsync(async () =>
            {
                shipment.Status = status;

                if (status == ShipmentStatus.Delivered)
                {
                    shipment.DeliveredDate = DateTime.UtcNow;
                    await _repository.UpdateAsync(shipment);

                    // Giao thành công -> hoàn tất đơn (thanh toán COD, cộng điểm, thống kê cửa hàng)
                    await _orderService.CompleteAsync(shipment.OrderId);
                }
                else
                {
                    // Shipping (giao lại) hoặc Failed (giao thất bại)
                    if (status == ShipmentStatus.Shipping)
                        shipment.ShippedDate = DateTime.UtcNow;

                    await _repository.UpdateAsync(shipment);
                }
            });

            return (await GetByIdAsync(id))!;
        }

        private async Task<Customer> GetCustomerByUserIdOrThrowAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                throw new ForbiddenException("Không tìm thấy thông tin xác thực tài khoản.");

            return await _context.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ApplicationUserId == userId)
                ?? throw new ForbiddenException("Tài khoản chưa được liên kết với hồ sơ khách hàng.");
        }

        private static string? NormalizeTrackingNumber(string? trackingNumber)
            => string.IsNullOrWhiteSpace(trackingNumber) ? null : trackingNumber.Trim();

        private static string? NormalizeStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return null;
            return ShipmentStatus.All.FirstOrDefault(s => string.Equals(s, status.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}
