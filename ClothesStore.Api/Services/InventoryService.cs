// [THÊM MỚI] File mới - toàn bộ nội dung file này là phần thêm.
// Mục đích: Service tồn kho dùng chung cho OrderService, OrderItemService, CartService, ReturnRequestService
using ClothesStore.Api.Common;
using ClothesStore.Api.Interface.Repositories;
using ClothesStore.Api.Interface.Services;
using ClothesStore.Api.Models;

namespace ClothesStore.Api.Services
{
    // Nghiệp vụ tồn kho: kiểm tra, trừ kho khi đặt hàng, hoàn kho khi hủy / trả hàng
    public class InventoryService : IInventoryService
    {
        private readonly IStoreStockRepository _stockRepository;

        public InventoryService(IStoreStockRepository stockRepository)
        {
            _stockRepository = stockRepository;
        }

        public async Task<int> ResolveStoreAsync(int? storeId, IEnumerable<StockLine> lines)
        {
            var required = Merge(lines);
            if (required.Count == 0)
                throw new BusinessException("Đơn hàng phải có ít nhất một sản phẩm.");

            var stocks = (await _stockRepository.GetByVariantIdsAsync(required.Keys)).ToList();

            // Khách / nhân viên chỉ định cửa hàng -> kiểm tra cửa hàng đó
            if (storeId.HasValue)
            {
                if (!await _stockRepository.StoreExistsAsync(storeId.Value))
                    throw new NotFoundException("Cửa hàng không tồn tại.");

                var unavailable = required
                    .Select(line =>
                    {
                        var available = stocks.FirstOrDefault(s => s.StoreId == storeId.Value && s.VariantId == line.Key)?.Quantity ?? 0;
                        return available < line.Value
                            ? CreateUnavailableItem(stocks, line.Key, available, line.Value)
                            : null;
                    })
                    .Where(item => item is not null)
                    .Select(item => item!)
                    .ToList();

                if (unavailable.Count > 0)
                    throw new StockAvailabilityException(
                        "Cửa hàng đã chọn không đủ hàng cho các sản phẩm sau.", unavailable);

                return storeId.Value;
            }

            // Tự chọn cửa hàng đáp ứng được toàn bộ đơn (ưu tiên cửa hàng còn nhiều hàng nhất)
            var candidate = stocks
                .GroupBy(s => s.StoreId)
                .Where(g => required.All(r => g.Any(s => s.VariantId == r.Key && s.Quantity >= r.Value)))
                .OrderByDescending(g => g.Sum(s => s.Quantity))
                .Select(g => (int?)g.Key)
                .FirstOrDefault();

            if (candidate is null)
            {
                var availability = required
                    .Select(line =>
                    {
                        var available = stocks
                            .Where(s => s.VariantId == line.Key)
                            .Select(s => s.Quantity)
                            .DefaultIfEmpty(0)
                            .Max();
                        return (line.Key, line.Value, Available: Math.Max(0, available));
                    })
                    .ToList();
                var unavailable = availability
                    .Where(item => item.Available < item.Value)
                    .Select(item => CreateUnavailableItem(stocks, item.Key, item.Available, item.Value))
                    .ToList();

                if (unavailable.Count > 0)
                    throw new StockAvailabilityException(
                        "Không cửa hàng nào có đủ số lượng cho các sản phẩm sau.", unavailable);

                var messageItems = availability
                    .Select(item => CreateUnavailableItem(stocks, item.Key, item.Available, item.Value));
                throw new StockAvailabilityException(
                    "Không có một cửa hàng nào đủ hàng để đáp ứng toàn bộ giỏ hàng. Tình trạng từng sản phẩm:",
                    messageItems);
            }

            return candidate.Value;
        }

        public async Task DecreaseStockAsync(int storeId, IEnumerable<StockLine> lines)
        {
            var required = Merge(lines);
            var stocks = (await _stockRepository.GetByVariantIdsAsync(required.Keys))
                .Where(stock => stock.StoreId == storeId)
                .ToDictionary(stock => stock.VariantId);
            var unavailable = required
                .Where(line => !stocks.TryGetValue(line.Key, out var stock) || stock.Quantity < line.Value)
                .Select(line => CreateUnavailableItem(
                    stocks.Values,
                    line.Key,
                    stocks.TryGetValue(line.Key, out var stock) ? stock.Quantity : 0,
                    line.Value))
                .ToList();

            if (unavailable.Count > 0)
                throw new StockAvailabilityException("Cửa hàng không còn đủ hàng cho các sản phẩm sau.", unavailable);

            foreach (var (variantId, quantity) in required)
            {
                var stock = stocks[variantId];
                stock.Quantity -= quantity;
                await _stockRepository.UpdateAsync(stock);
            }
        }

        public async Task IncreaseStockAsync(int storeId, IEnumerable<StockLine> lines)
        {
            foreach (var (variantId, quantity) in Merge(lines))
            {
                var stock = await _stockRepository.GetByStoreAndVariantAsync(storeId, variantId);
                if (stock is null)
                {
                    await _stockRepository.AddAsync(new StoreStock
                    {
                        StoreId = storeId,
                        VariantId = variantId,
                        Quantity = quantity
                    });
                }
                else
                {
                    stock.Quantity += quantity;
                    await _stockRepository.UpdateAsync(stock);
                }
            }
        }

        public async Task<int> GetTotalStockAsync(int variantId)
        {
            var stocks = await _stockRepository.GetByVariantIdsAsync(new[] { variantId });
            return stocks.Sum(s => s.Quantity);
        }

        // Gộp các dòng trùng variant, bỏ dòng số lượng <= 0
        private static Dictionary<int, int> Merge(IEnumerable<StockLine> lines)
            => lines
                .Where(l => l.Quantity > 0)
                .GroupBy(l => l.VariantId)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

        private static UnavailableStockItem CreateUnavailableItem(
            IEnumerable<StoreStock> stocks,
            int variantId,
            int availableQuantity,
            int requestedQuantity)
        {
            var variant = stocks.FirstOrDefault(stock => stock.VariantId == variantId)?.ProductVariant;
            return new UnavailableStockItem(
                variant?.Product?.Name ?? $"Sản phẩm #{variantId}",
                variant?.Color,
                variant?.Size,
                Math.Max(0, availableQuantity),
                requestedQuantity);
        }
    }
}
