// [THÊM MỚI] Test case TC08, TC09, TC23 - Tìm / lọc / xóa sản phẩm
// Chạy: Visual Studio -> Test -> Test Explorer -> Run All
using ClothesStore.Api.Common;
using ClothesStore.Api.Interface.Services;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Tests
{
    public class SanPhamTests
    {
        [Fact(DisplayName = "TC08 - Tìm sản phẩm", Skip = "Tìm kiếm chạy bằng JavaScript ở trang shop/products.html -> kiểm thử thủ công trên giao diện")]
        public void TC08_TimSanPham() { }

        [Fact(DisplayName = "TC09 - Lọc sản phẩm", Skip = "Lọc danh mục / giá / sắp xếp chạy bằng JavaScript ở shop/products.html -> kiểm thử thủ công trên giao diện")]
        public void TC09_LocSanPham() { }

        [Fact(DisplayName = "TC23 - Xóa sản phẩm đã có đơn hàng: báo không thể xóa, dữ liệu giữ nguyên")]
        public async Task TC23_SanPham_XoaKhiDaBan()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            await TestHelper.CreateCompletedOrderAsync(sp, d, quantity: 1, orderDate: DateTime.UtcNow);

            var ex = await Assert.ThrowsAsync<BusinessException>(() => sp.Get<IProductService>().DeleteAsync(d.Product.Id));

            Assert.Equal("Sản phẩm đã phát sinh đơn hàng, không thể xóa.", ex.Message);
            Assert.True(await sp.Db().Products.AnyAsync(p => p.Id == d.Product.Id));
            Assert.Equal(2, await sp.Db().ProductVariants.CountAsync());
        }
    }
}
