// [THÊM MỚI] Test case TC19, TC20, TC21 - Đổi / trả hàng
// Chạy: Visual Studio -> Test -> Test Explorer -> Run All
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.Order;
using ClothesStore.Api.DTOs.ReturnRequest;
using ClothesStore.Api.Interface.Services;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Tests
{
    public class DoiTraTests
    {
        [Fact(DisplayName = "TC19 - Đổi/trả đơn quá 30 ngày: báo quá thời hạn")]
        public async Task TC19_DoiTra_QuaHan()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var order = await TestHelper.CreateCompletedOrderAsync(sp, d, quantity: 1, orderDate: DateTime.UtcNow.AddDays(-31));

            var ex = await Assert.ThrowsAsync<BusinessException>(() => sp.Get<IReturnRequestService>().CreateAsync(new CreateReturnRequestDto
            {
                OrderId = order.Id,
                Reason = "Không vừa",
                Items = { new CreateReturnItemDto { OrderItemId = order.OrderItems.First().Id, Quantity = 1 } }
            }, TestHelper.UserId));

            Assert.Equal("Đơn hàng đã quá thời hạn đổi/trả (30 ngày).", ex.Message);
        }

        [Fact(DisplayName = "TC20 - Trả số lượng lớn hơn đã mua: báo chỉ còn trả tối đa 1 chiếc")]
        public async Task TC20_DoiTra_VuotSoLuong()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var order = await TestHelper.CreateCompletedOrderAsync(sp, d, quantity: 1, orderDate: DateTime.UtcNow.AddDays(-2));
            var itemId = order.OrderItems.First().Id;

            var ex = await Assert.ThrowsAsync<BusinessException>(() => sp.Get<IReturnRequestService>().CreateAsync(new CreateReturnRequestDto
            {
                OrderId = order.Id,
                Reason = "Không vừa",
                Items = { new CreateReturnItemDto { OrderItemId = itemId, Quantity = 2 } }
            }, TestHelper.UserId));

            Assert.Equal($"Sản phẩm #{itemId} chỉ còn có thể trả tối đa 1 chiếc.", ex.Message);
        }

        [Fact(DisplayName = "TC21 - Duyệt rồi hoàn tất yêu cầu trả: nhập lại kho, trừ điểm, thanh toán Refunded")]
        public async Task TC21_DoiTra_HoanTat()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            await TestHelper.LinkCustomerToUserAsync(sp, d);
            d.AddToCart(sp.Db(), d.VariantM, 3);
            var orders = sp.Get<IOrderService>();
            var order = await orders.CheckoutAsync(new CheckoutRequest { CustomerId = d.Customer.Id, AddressId = d.Address.Id });
            await orders.ConfirmAsync(order.Id);
            await orders.CompleteAsync(order.Id);                         // khách được +59 điểm, kho còn 7
            var itemId = (await sp.Db().OrderItems.AsNoTracking().SingleAsync(i => i.OrderId == order.Id)).Id;

            var returns = sp.Get<IReturnRequestService>();
            var request = await returns.CreateAsync(new CreateReturnRequestDto
            {
                OrderId = order.Id,
                Reason = "Không vừa",
                Items = { new CreateReturnItemDto { OrderItemId = itemId, Quantity = 3 } }
            }, TestHelper.UserId);
            Assert.Equal(ReturnStatus.Pending, request.Status);
            await returns.ApproveAsync(request.Id);
            await returns.CompleteAsync(request.Id);

            var db = sp.Db();
            db.ChangeTracker.Clear();
            var saved = await db.Orders.Include(o => o.PaymentTransaction).SingleAsync(o => o.Id == order.Id);
            Assert.Equal(10, d.StockOf(db, d.VariantM));                   // hàng nhập lại kho
            Assert.Equal(0, await db.LoyaltyTransactions.Where(t => t.CustomerId == d.Customer.Id).SumAsync(t => t.PointsChange)); // +59 rồi -59
            Assert.Equal(PaymentStatus.Refunded, saved.PaymentTransaction!.Status);   // trả hết -> Refunded (trả 1 phần -> PartiallyRefunded)
            Assert.Equal(OrderStatus.Returned, saved.Status);
            Assert.Equal(ReturnStatus.Completed, (await db.ReturnRequests.SingleAsync()).Status);
        }
    }
}
