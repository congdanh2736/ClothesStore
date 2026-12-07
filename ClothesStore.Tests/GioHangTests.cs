// [THÊM MỚI] Test case TC10, TC11, TC12 - Giỏ hàng
// Chạy: Visual Studio -> Test -> Test Explorer -> Run All
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.Cart;
using ClothesStore.Api.Interface.Services;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Tests
{
    public class GioHangTests
    {
        [Fact(DisplayName = "TC10 - Thêm vào giỏ khi chưa chọn size: API từ chối (nút trên giao diện cũng bị khóa)")]
        public async Task TC10_GioHang_ChuaChonSize()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            await TestHelper.LinkCustomerToUserAsync(sp, d);

            // Chưa chọn size = chưa có biến thể (VariantId = 0)
            var ex = await Assert.ThrowsAsync<NotFoundException>(() => sp.Get<ICartService>()
                .AddItemToCartAsync(new AddToCartRequestDto { CustomerId = d.Customer.Id, VariantId = 0, Quantity = 1 }, TestHelper.UserId, false));
            Assert.Equal("Biến thể sản phẩm không tồn tại.", ex.Message);
        }

        [Fact(DisplayName = "TC11 - Thêm số lượng lớn hơn tồn kho: báo \"Sản phẩm chỉ còn N chiếc trong kho.\"")]
        public async Task TC11_GioHang_VuotTonKho()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            await TestHelper.LinkCustomerToUserAsync(sp, d);

            var ex = await Assert.ThrowsAsync<BusinessException>(() => sp.Get<ICartService>()
                .AddItemToCartAsync(new AddToCartRequestDto { CustomerId = d.Customer.Id, VariantId = d.VariantM.VariantId, Quantity = 9999 }, TestHelper.UserId, false));

            Assert.Equal("Sản phẩm chỉ còn 10 chiếc trong kho.", ex.Message);
            Assert.Equal(0, await sp.Db().CartItems.CountAsync());
        }

        [Fact(DisplayName = "TC12 - Thêm cùng biến thể 2 lần: giỏ chỉ 1 dòng, số lượng = 2")]
        public async Task TC12_GioHang_CongDon()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            await TestHelper.LinkCustomerToUserAsync(sp, d);
            var cart = sp.Get<ICartService>();
            var request = new AddToCartRequestDto { CustomerId = d.Customer.Id, VariantId = d.VariantM.VariantId, Quantity = 1 };

            await cart.AddItemToCartAsync(request, TestHelper.UserId, false);
            var result = await cart.AddItemToCartAsync(request, TestHelper.UserId, false);

            var item = Assert.Single(result.Items);
            Assert.Equal(2, item.Quantity);
        }
    }
}
