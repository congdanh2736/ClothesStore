using ClothesStore.Api.Common;
using ClothesStore.Api.Controllers;
using ClothesStore.Api.DTOs.Order;
using ClothesStore.Api.DTOs.OrderItem;
using ClothesStore.Api.DTOs.PaymentTransaction;
using ClothesStore.Api.DTOs.Promotion;
using ClothesStore.Api.DTOs.Shipment;
using ClothesStore.Api.Interface.Services;
using ClothesStore.Api.Models;
using ClothesStore.Api.Validators.Order;
using ClothesStore.Api.Validators.PaymentTransaction;
using ClothesStore.Api.Validators.Promotion;
using ClothesStore.Api.Validators.Shipment;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Tests
{
    public class Group4RulesTests
    {
        [Fact(DisplayName = "G4-01 - PaymentTransactionValidators không crash khi null và chuẩn hóa Status")]
        public void G4_01_PaymentTransactionValidators()
        {
            var createValidator = new CreatePaymentTransactionRequestValidator();
            var createRes = createValidator.Validate(new CreatePaymentTransactionRequest { OrderId = 1, PaymentMethod = null! });
            Assert.False(createRes.IsValid);

            var updateValidator = new UpdatePaymentTransactionRequestValidator();
            var updateRes = updateValidator.Validate(new UpdatePaymentTransactionRequest { PaymentMethod = null! });
            Assert.False(updateRes.IsValid);

            var statusValidator = new UpdatePaymentStatusRequestValidator();
            Assert.True(statusValidator.Validate(new UpdatePaymentStatusRequest { Status = " paid " }).IsValid);
            Assert.False(statusValidator.Validate(new UpdatePaymentStatusRequest { Status = null! }).IsValid);
            Assert.False(statusValidator.Validate(new UpdatePaymentStatusRequest { Status = "Refunded" }).IsValid);
        }

        [Fact(DisplayName = "G4-02 - OrderValidators chặn phần tử null trong Items và PaymentMethod không hợp lệ")]
        public void G4_02_OrderValidators()
        {
            var createValidator = new CreateOrderRequestValidator();
            var nullItemCreate = createValidator.Validate(new CreateOrderRequest
            {
                CustomerId = 1,
                AddressId = 1,
                PaymentMethod = "COD",
                Items = new List<CreateOrderItemRequest> { null! }
            });
            Assert.False(nullItemCreate.IsValid);

            var badMethodCreate = createValidator.Validate(new CreateOrderRequest
            {
                CustomerId = 1,
                AddressId = 1,
                PaymentMethod = "Bitcoin",
                Items = new List<CreateOrderItemRequest> { new() { OrderId = 0, VariantId = 1, Quantity = 1 } }
            });
            Assert.False(badMethodCreate.IsValid);

            var checkoutValidator = new CheckoutRequestValidator();
            var badMethodCheckout = checkoutValidator.Validate(new CheckoutRequest
            {
                CustomerId = 1,
                AddressId = 1,
                PaymentMethod = "Bitcoin"
            });
            Assert.False(badMethodCheckout.IsValid);

            var updateValidator = new UpdateOrderRequestValidator();
            var nullItemUpdate = updateValidator.Validate(new UpdateOrderRequest
            {
                AddressId = 1,
                Items = new List<UpdateOrderItemRequest> { null! }
            });
            Assert.False(nullItemUpdate.IsValid);
        }

        [Fact(DisplayName = "G4-03 - PromotionValidators & ShipmentValidators chặn khoảng trắng/null và không phân biệt hoa thường")]
        public void G4_03_PromotionAndShipmentValidators()
        {
            var promoValidator = new CreatePromotionRequestValidator();
            Assert.False(promoValidator.Validate(new CreatePromotionRequest
            {
                Code = "SALE 10K",
                DiscountValue = 10000m,
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddDays(5)
            }).IsValid);

            var shipValidator = new UpdateShipmentStatusValidator();
            Assert.True(shipValidator.Validate(new UpdateShipmentStatusDto { Status = " delivered " }).IsValid);
            Assert.False(shipValidator.Validate(new UpdateShipmentStatusDto { Status = null! }).IsValid);
        }

        [Fact(DisplayName = "G4-04 - Chặn sửa sản phẩm hoặc mã khuyến mãi khi đơn đã Paid, vẫn cho đổi AddressId khi Pending")]
        public async Task G4_04_BlockOrderAndItemChangesAfterPaid()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var address2 = new Address { Street = "2 Nguyễn Huệ", District = "Quận 1", City = "TP.HCM", Country = "Việt Nam", CustomerId = d.Customer.Id };
            sp.Db().Addresses.Add(address2);
            var promo = SampleData.AddPromotion(sp.Db(), "GIAM10K", 10000m, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(5));
            await sp.Db().SaveChangesAsync();

            d.AddToCart(sp.Db(), d.VariantM, 1);
            var orderService = sp.Get<IOrderService>();
            var orderItemService = sp.Get<IOrderItemService>();
            var paymentService = sp.Get<IPaymentTransactionService>();

            var order = await orderService.CheckoutAsync(new CheckoutRequest
            {
                CustomerId = d.Customer.Id,
                AddressId = d.Address.Id,
                PaymentMethod = "VNPay"
            });

            var payment = await sp.Db().PaymentTransactions.AsNoTracking().SingleAsync(p => p.OrderId == order.Id);
            var payRes = await paymentService.UpdateStatusAsync(payment.Id, new UpdatePaymentStatusRequest
            {
                Status = "Paid",
                TransactionCode = "VNP123"
            });
            Assert.True(payRes.Success);

            // Chặn đổi PromotionId hoặc sửa Items khi đã Paid
            var updPromoRes = await orderService.UpdateAsync(order.Id, new UpdateOrderRequest
            {
                AddressId = d.Address.Id,
                PromotionId = promo.Id
            });
            Assert.False(updPromoRes.Success);
            Assert.Contains("đã thanh toán", updPromoRes.Error);

            var updItemsRes = await orderService.UpdateAsync(order.Id, new UpdateOrderRequest
            {
                AddressId = d.Address.Id,
                Items = new List<UpdateOrderItemRequest> { new() { VariantId = d.VariantL.VariantId, Quantity = 1 } }
            });
            Assert.False(updItemsRes.Success);

            // Vẫn cho đổi AddressId khi đơn còn Pending
            var updAddressRes = await orderService.UpdateAsync(order.Id, new UpdateOrderRequest
            {
                AddressId = address2.Id
            });
            Assert.True(updAddressRes.Success);

            // OrderItemService cũng chặn thêm/sửa/xóa khi đơn đã Paid
            var addItemRes = await orderItemService.CreateAsync(new CreateOrderItemRequest
            {
                OrderId = order.Id,
                VariantId = d.VariantL.VariantId,
                Quantity = 1
            });
            Assert.False(addItemRes.Success);

            var existingItemId = order.OrderItems.Single().OrderItemId;
            var editItemRes = await orderItemService.UpdateAsync(existingItemId, new UpdateOrderItemRequest
            {
                VariantId = d.VariantM.VariantId,
                Quantity = 2
            });
            Assert.False(editItemRes.Success);

            await Assert.ThrowsAsync<BusinessException>(() => orderItemService.DeleteAsync(existingItemId));
        }

        [Fact(DisplayName = "G4-05 - OrderService ConfirmAsync và CompleteAsync chặn đơn thiếu PaymentTransaction")]
        public async Task G4_05_ConfirmAndCompleteRequirePaymentTransaction()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var db = sp.Db();

            var pendingOrder = new Order
            {
                CustomerId = d.Customer.Id,
                AddressId = d.Address.Id,
                StoreId = d.Store.Id,
                Status = OrderStatus.Pending,
                TotalAmount = 199000m,
                OrderItems = { new OrderItem { VariantId = d.VariantM.VariantId, Quantity = 1, Price = 199000m } }
            };
            var confirmedOrder = new Order
            {
                CustomerId = d.Customer.Id,
                AddressId = d.Address.Id,
                StoreId = d.Store.Id,
                Status = OrderStatus.Confirmed,
                TotalAmount = 199000m,
                OrderItems = { new OrderItem { VariantId = d.VariantM.VariantId, Quantity = 1, Price = 199000m } }
            };
            db.Orders.AddRange(pendingOrder, confirmedOrder);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var orderService = sp.Get<IOrderService>();
            var exConfirm = await Assert.ThrowsAsync<BusinessException>(() => orderService.ConfirmAsync(pendingOrder.Id));
            Assert.Contains("chưa có giao dịch thanh toán", exConfirm.Message);

            var exComplete = await Assert.ThrowsAsync<BusinessException>(() => orderService.CompleteAsync(confirmedOrder.Id));
            Assert.Contains("chưa có giao dịch thanh toán", exComplete.Message);
        }

        [Fact(DisplayName = "G4-06 - PaymentTransactionService kiểm tra trạng thái đơn khi tạo/cập nhật/xóa và xóa TransactionCode khi đổi phương thức")]
        public async Task G4_06_PaymentTransactionRules()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var db = sp.Db();

            var completedNoPay = new Order
            {
                CustomerId = d.Customer.Id,
                AddressId = d.Address.Id,
                StoreId = d.Store.Id,
                Status = OrderStatus.Completed,
                TotalAmount = 199000m,
                OrderItems = { new OrderItem { VariantId = d.VariantM.VariantId, Quantity = 1, Price = 199000m } }
            };
            var pendingOrder = new Order
            {
                CustomerId = d.Customer.Id,
                AddressId = d.Address.Id,
                StoreId = d.Store.Id,
                Status = OrderStatus.Pending,
                TotalAmount = 199000m,
                OrderItems = { new OrderItem { VariantId = d.VariantM.VariantId, Quantity = 1, Price = 199000m } },
                PaymentTransaction = new PaymentTransaction { PaymentMethod = "Momo", Status = PaymentStatus.Failed, TransactionCode = "MOMO_OLD" }
            };
            var refundedOrder = new Order
            {
                CustomerId = d.Customer.Id,
                AddressId = d.Address.Id,
                StoreId = d.Store.Id,
                Status = OrderStatus.Cancelled,
                TotalAmount = 199000m,
                OrderItems = { new OrderItem { VariantId = d.VariantM.VariantId, Quantity = 1, Price = 199000m } },
                PaymentTransaction = new PaymentTransaction { PaymentMethod = "VNPay", Status = PaymentStatus.Refunded, TransactionCode = "VNP_REF" }
            };
            db.Orders.AddRange(completedNoPay, pendingOrder, refundedOrder);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var paymentService = sp.Get<IPaymentTransactionService>();

            // Chặn tạo giao dịch mới cho đơn Completed
            var createOnCompleted = await paymentService.CreateAsync(new CreatePaymentTransactionRequest
            {
                OrderId = completedNoPay.Id,
                PaymentMethod = "COD"
            });
            Assert.False(createOnCompleted.Success);

            // Chặn xóa giao dịch khi đơn chưa Cancelled
            var pendingTxId = pendingOrder.PaymentTransaction!.Id;
            await Assert.ThrowsAsync<BusinessException>(() => paymentService.DeleteAsync(pendingTxId));

            // Đổi phương thức -> reset Status = Pending và xóa TransactionCode cũ
            var switchRes = await paymentService.UpdateAsync(pendingTxId, new UpdatePaymentTransactionRequest { PaymentMethod = "cod" });
            Assert.True(switchRes.Success);
            var switched = await db.PaymentTransactions.AsNoTracking().SingleAsync(p => p.Id == pendingTxId);
            Assert.Equal("COD", switched.PaymentMethod);
            Assert.Equal(PaymentStatus.Pending, switched.Status);
            Assert.Null(switched.TransactionCode);

            // Chặn xóa giao dịch đã Refunded dù đơn đã Cancelled
            await Assert.ThrowsAsync<BusinessException>(() => paymentService.DeleteAsync(refundedOrder.PaymentTransaction!.Id));
        }

        [Fact(DisplayName = "G4-07 - PromotionService chuẩn hóa mã, check trùng không phân biệt hoa thường, chặn sửa mã/giá đã dùng")]
        public async Task G4_07_PromotionRules()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            var promoService = sp.Get<IPromotionService>();
            var orderService = sp.Get<IOrderService>();

            var created = await promoService.CreateAsync(new CreatePromotionRequest
            {
                Code = "  sale20k ",
                DiscountValue = 20000m,
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(5)
            });
            Assert.True(created.Success);
            Assert.Equal("SALE20K", created.Data!.Code);

            var dup = await promoService.CreateAsync(new CreatePromotionRequest
            {
                Code = "Sale20K",
                DiscountValue = 30000m,
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddDays(3)
            });
            Assert.False(dup.Success);

            var withSpace = await promoService.CreateAsync(new CreatePromotionRequest
            {
                Code = "SALE 30K",
                DiscountValue = 30000m,
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddDays(3)
            });
            Assert.False(withSpace.Success);

            // Áp mã cho 1 đơn hàng (checkout không phân biệt hoa thường)
            d.AddToCart(sp.Db(), d.VariantM, 1);
            await orderService.CheckoutAsync(new CheckoutRequest
            {
                CustomerId = d.Customer.Id,
                AddressId = d.Address.Id,
                PromotionCode = "sale20k"
            });

            // Không cho đổi Code hoặc DiscountValue khi đã có đơn dùng
            var changeCode = await promoService.UpdateAsync(created.Data.Id, new UpdatePromotionRequest
            {
                Code = "NEWCODE",
                DiscountValue = 20000m,
                StartDate = created.Data.StartDate,
                EndDate = created.Data.EndDate.AddDays(2)
            });
            Assert.False(changeCode.Success);

            var changeVal = await promoService.UpdateAsync(created.Data.Id, new UpdatePromotionRequest
            {
                Code = "SALE20K",
                DiscountValue = 50000m,
                StartDate = created.Data.StartDate,
                EndDate = created.Data.EndDate.AddDays(2)
            });
            Assert.False(changeVal.Success);

            // Vẫn cho cập nhật EndDate
            var changeDate = await promoService.UpdateAsync(created.Data.Id, new UpdatePromotionRequest
            {
                Code = "sale20k",
                DiscountValue = 20000m,
                StartDate = created.Data.StartDate,
                EndDate = created.Data.EndDate.AddDays(10)
            });
            Assert.True(changeDate.Success);
        }

        [Fact(DisplayName = "G4-08 - ShipmentService chặn sửa vận đơn khi đơn Cancelled và chuẩn hóa TrackingNumber")]
        public async Task G4_08_ShipmentRules()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            d.AddToCart(sp.Db(), d.VariantM, 1);

            var orderService = sp.Get<IOrderService>();
            var shipmentService = sp.Get<IShipmentService>();

            var order = await orderService.CheckoutAsync(new CheckoutRequest { CustomerId = d.Customer.Id, AddressId = d.Address.Id });
            await orderService.ConfirmAsync(order.Id);

            var shipment = await shipmentService.CreateAsync(new CreateShipmentDto
            {
                OrderId = order.Id,
                Carrier = "GHN",
                TrackingNumber = "   "
            });
            Assert.Null(shipment.TrackingNumber);

            await shipmentService.UpdateStatusAsync(shipment.Id, new UpdateShipmentStatusDto { Status = " failed " });
            await orderService.CancelAsync(order.Id);

            var ex = await Assert.ThrowsAsync<BusinessException>(() => shipmentService.UpdateAsync(shipment.Id, new UpdateShipmentDto
            {
                Carrier = "GHTK",
                TrackingNumber = "GHTK123"
            }));
            Assert.Contains("Shipping", ex.Message);
        }

        [Fact(DisplayName = "G4-09 - Phân quyền sở hữu (IDOR) và quyền Staff cho OrderController.Create")]
        public async Task G4_09_IdorAndRoleGuards()
        {
            using var sp = TestHelper.BuildServices();
            var d = SampleData.Create(sp.Db());
            await TestHelper.LinkCustomerToUserAsync(sp, d);

            var customer2 = new Customer { FirstName = "Trần", LastName = "Bình", ApplicationUserId = "user-khach-2", Cart = new Cart() };
            sp.Db().Customers.Add(customer2);
            await sp.Db().SaveChangesAsync();
            sp.Db().ChangeTracker.Clear();

            d.AddToCart(sp.Db(), d.VariantM, 1);
            var orderService = sp.Get<IOrderService>();
            var orderItemService = sp.Get<IOrderItemService>();
            var paymentService = sp.Get<IPaymentTransactionService>();
            var shipmentService = sp.Get<IShipmentService>();

            var order = await orderService.CheckoutAsync(
                new CheckoutRequest { CustomerId = d.Customer.Id, AddressId = d.Address.Id },
                TestHelper.UserId,
                isStaff: false);

            var itemId = order.OrderItems.Single().OrderItemId;
            var paymentId = (await sp.Db().PaymentTransactions.AsNoTracking().SingleAsync(p => p.OrderId == order.Id)).Id;

            // Khách 2 không thể xem/đặt hộ/sửa/hủy đơn của Khách 1
            await Assert.ThrowsAsync<ForbiddenException>(() => orderService.GetByIdAsync(order.Id, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => orderService.GetByCustomerIdAsync(d.Customer.Id, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => orderService.CheckoutAsync(
                new CheckoutRequest { CustomerId = d.Customer.Id, AddressId = d.Address.Id }, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => orderService.UpdateAsync(order.Id,
                new UpdateOrderRequest { AddressId = d.Address.Id }, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => orderService.CancelAsync(order.Id, "user-khach-2", isStaff: false));

            // Khách 2 không thể thao tác OrderItem hoặc PaymentTransaction của Khách 1
            await Assert.ThrowsAsync<ForbiddenException>(() => orderItemService.GetByIdAsync(itemId, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => orderItemService.CreateAsync(
                new CreateOrderItemRequest { OrderId = order.Id, VariantId = d.VariantL.VariantId, Quantity = 1 }, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => orderItemService.UpdateAsync(itemId,
                new UpdateOrderItemRequest { VariantId = d.VariantM.VariantId, Quantity = 2 }, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => orderItemService.DeleteAsync(itemId, "user-khach-2", isStaff: false));

            await Assert.ThrowsAsync<ForbiddenException>(() => paymentService.GetByIdAsync(paymentId, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => paymentService.UpdateAsync(paymentId,
                new UpdatePaymentTransactionRequest { PaymentMethod = "Cash" }, "user-khach-2", isStaff: false));

            // Khách 2 không thể xem Shipment của Khách 1
            await orderService.ConfirmAsync(order.Id);
            var shipment = await shipmentService.CreateAsync(new CreateShipmentDto { OrderId = order.Id, Carrier = "GHN" });
            await Assert.ThrowsAsync<ForbiddenException>(() => shipmentService.GetByIdAsync(shipment.Id, "user-khach-2", isStaff: false));
            await Assert.ThrowsAsync<ForbiddenException>(() => shipmentService.GetByOrderIdAsync(order.Id, "user-khach-2", isStaff: false));

            // Khách 1 cũng không thể tự hủy khi Shipment đã Failed (chỉ Staff mới được hủy ở trạng thái Shipping)
            await shipmentService.UpdateStatusAsync(shipment.Id, new UpdateShipmentStatusDto { Status = ShipmentStatus.Failed });
            await Assert.ThrowsAsync<BusinessException>(() => orderService.CancelAsync(order.Id, TestHelper.UserId, isStaff: false));

            // OrderController.Create chỉ cho phép Staff (Admin, Employee)
            var createRoles = TestHelper.RolesOf(typeof(OrderController), nameof(OrderController.Create));
            Assert.Contains("Admin", createRoles);
            Assert.Contains("Employee", createRoles);
            Assert.DoesNotContain("Customer", createRoles);
        }
    }
}
