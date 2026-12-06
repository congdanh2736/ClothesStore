// [THÊM MỚI] Test case TC13, TC14, TC15, TC16, TC17, TC18 - Đặt hàng, hủy đơn, hoàn tất đơn
// Chạy: Visual Studio -> Test -> Test Explorer -> Run All
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.Order;
using ClothesStore.Api.Interface.Services;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Tests
{
    public class DatHangTests
    {
        [Fact(DisplayName = "TC13 - Đặt hàng COD: đơn Pending, trừ tồn kho, giỏ trống")]
        public async Task TC13_DatHang_ThanhCong()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            d.AddToCart(sp.Db(), d.VariantM, 3);

            var order = await sp.Get<IOrderService>().CheckoutAsync(new CheckoutRequest
            { CustomerId = d.Customer.Id, AddressId = d.Address.Id, PaymentMethod = "COD" });

            var saved = await sp.Db().Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id);
            Assert.Equal(OrderStatus.Pending, saved.Status);
            Assert.Equal(597000m, saved.TotalAmount);
            Assert.Equal(7, d.StockOf(sp.Db(), d.VariantM));           // 10 - 3
            Assert.Equal(0, await sp.Db().CartItems.CountAsync());      // giỏ đã trống
        }

        [Fact(DisplayName = "TC14 - Mã khuyến mãi hết hạn: báo lỗi, không tạo đơn")]
        public async Task TC14_DatHang_MaHetHan()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            d.AddToCart(sp.Db(), d.VariantM, 1);
            SampleData.AddPromotion(sp.Db(), "HETHAN10K", 10000m, DateTime.UtcNow.AddDays(-30), DateTime.UtcNow.AddDays(-1));

            var ex = await Assert.ThrowsAsync<BusinessException>(() => sp.Get<IOrderService>().CheckoutAsync(new CheckoutRequest
            { CustomerId = d.Customer.Id, AddressId = d.Address.Id, PromotionCode = "HETHAN10K" }));

            Assert.Contains("hết hạn", ex.Message);
            Assert.Equal(0, await sp.Db().Orders.CountAsync());
            Assert.Equal(1, await sp.Db().CartItems.CountAsync());   // giỏ vẫn còn
        }

        [Fact(DisplayName = "TC15 - Mã giảm lớn hơn tiền hàng: giảm = 50.000đ, tổng = 0đ (không âm)")]
        public async Task TC15_DatHang_MaLonHonTienHang()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var variant = await sp.Db().ProductVariants.SingleAsync(v => v.VariantId == d.VariantM.VariantId);
            variant.Price = 50000m;
            await sp.Db().SaveChangesAsync();
            d.AddToCart(sp.Db(), d.VariantM, 1);
            SampleData.AddPromotion(sp.Db(), "GIAM200K", 200000m, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(7));

            var order = await sp.Get<IOrderService>().CheckoutAsync(new CheckoutRequest
            { CustomerId = d.Customer.Id, AddressId = d.Address.Id, PromotionCode = "GIAM200K" });

            var saved = await sp.Db().Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id);
            Assert.Equal(50000m, saved.DiscountAmount);
            Assert.Equal(0m, saved.TotalAmount);
        }

        [Fact(DisplayName = "TC16 - Khách hủy đơn Pending: đơn Cancelled, tồn kho cộng lại đúng cửa hàng")]
        public async Task TC16_HuyDon_Pending()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            d.AddToCart(sp.Db(), d.VariantM, 3);
            var orders = sp.Get<IOrderService>();
            var order = await orders.CheckoutAsync(new CheckoutRequest { CustomerId = d.Customer.Id, AddressId = d.Address.Id });
            Assert.Equal(7, d.StockOf(sp.Db(), d.VariantM));

            await orders.CancelAsync(order.Id);

            var saved = await sp.Db().Orders.AsNoTracking().Include(o => o.PaymentTransaction).SingleAsync(o => o.Id == order.Id);
            Assert.Equal(OrderStatus.Cancelled, saved.Status);
            Assert.Equal(d.Store.Id, saved.StoreId);
            Assert.Equal(10, d.StockOf(sp.Db(), d.VariantM));
        }

        [Fact(DisplayName = "TC17 - Hủy đơn đã Completed: báo \"Không thể hủy đơn ở trạng thái Completed.\"")]
        public async Task TC17_HuyDon_Completed()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var order = await TestHelper.CreateCompletedOrderAsync(sp, d, quantity: 1, orderDate: DateTime.UtcNow);

            var ex = await Assert.ThrowsAsync<BusinessException>(() => sp.Get<IOrderService>().CancelAsync(order.Id));

            Assert.Equal("Không thể hủy đơn ở trạng thái Completed.", ex.Message);
        }

        [Fact(DisplayName = "TC18 - Xác nhận rồi hoàn tất đơn COD 597.000đ: thanh toán Paid, +59 điểm, xét hạng")]
        public async Task TC18_HoanTatDon()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            d.AddToCart(sp.Db(), d.VariantM, 3);   // 3 x 199.000 = 597.000đ
            var orders = sp.Get<IOrderService>();
            var order = await orders.CheckoutAsync(new CheckoutRequest { CustomerId = d.Customer.Id, AddressId = d.Address.Id, PaymentMethod = "COD" });

            await orders.ConfirmAsync(order.Id);
            await orders.CompleteAsync(order.Id);

            var db = sp.Db();
            db.ChangeTracker.Clear();
            var saved = await db.Orders.Include(o => o.PaymentTransaction).SingleAsync(o => o.Id == order.Id);
            Assert.Equal(OrderStatus.Completed, saved.Status);
            Assert.Equal(PaymentStatus.Paid, saved.PaymentTransaction!.Status);
            Assert.Equal(59, await db.LoyaltyTransactions.Where(t => t.CustomerId == d.Customer.Id).SumAsync(t => t.PointsChange));
            var customer = await db.Customers.Include(c => c.MembershipTier).SingleAsync(c => c.Id == d.Customer.Id);
            Assert.Equal("Đồng", customer.MembershipTier!.TierName);   // 59 điểm < 1.000 -> vẫn hạng Đồng
        }
    }
}
