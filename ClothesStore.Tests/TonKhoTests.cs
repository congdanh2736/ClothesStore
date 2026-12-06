// [THÊM MỚI] Test case TC22 - Tồn kho
// Chạy: Visual Studio -> Test -> Test Explorer -> Run All
using ClothesStore.Api.Common;
using ClothesStore.Api.DTOs.StoreStock;
using ClothesStore.Api.Interface.Services;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Tests
{
    public class TonKhoTests
    {
        [Fact(DisplayName = "TC22 - Xuất kho nhiều hơn tồn: báo \"Không đủ hàng để xuất (tồn hiện tại: 3).\"")]
        public async Task TC22_TonKho_XuatQuaTon()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var stocks = sp.Get<IStoreStockService>();
            await stocks.AdjustAsync(new AdjustStockDto { StoreId = d.Store.Id, VariantId = d.VariantM.VariantId, QuantityChange = -7 }); // còn 3

            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                stocks.AdjustAsync(new AdjustStockDto { StoreId = d.Store.Id, VariantId = d.VariantM.VariantId, QuantityChange = -5 }));

            Assert.Equal("Không đủ hàng để xuất (tồn hiện tại: 3).", ex.Message);
            Assert.Equal(3, d.StockOf(sp.Db(), d.VariantM));
        }
    }
}
