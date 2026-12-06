// [THÊM MỚI] Test case TC06, TC07 - Phân quyền
// Chạy: Visual Studio -> Test -> Test Explorer -> Run All
using ClothesStore.Api.Controllers;

namespace ClothesStore.Tests
{
    public class PhanQuyenTests
    {
        [Fact(DisplayName = "TC06 - Khách hàng không gọi được API quản trị")]
        public void TC06_PhanQuyen_KhachHang()
        {
            Assert.DoesNotContain("Customer", TestHelper.RolesOf(typeof(OrderController), nameof(OrderController.GetAll)));
            Assert.DoesNotContain("Customer", TestHelper.RolesOf(typeof(OrderController), nameof(OrderController.Confirm)));
            Assert.DoesNotContain("Customer", TestHelper.RolesOf(typeof(EmployeeController), nameof(EmployeeController.GetAll)));
            Assert.DoesNotContain("Customer", TestHelper.RolesOf(typeof(ChatbotAdminController), nameof(ChatbotAdminController.Stats)));
            Assert.NotEmpty(TestHelper.RolesOf(typeof(OrderController), nameof(OrderController.GetAll)));
        }

        [Fact(DisplayName = "TC07 - Nhân viên không vào được quản lý nhân viên / huấn luyện chatbot")]
        public void TC07_PhanQuyen_NhanVien()
        {
            Assert.Equal(new[] { "Admin" }, TestHelper.RolesOf(typeof(EmployeeController), nameof(EmployeeController.GetAll)));
            Assert.Equal(new[] { "Admin" }, TestHelper.RolesOf(typeof(ChatbotAdminController), nameof(ChatbotAdminController.Train)));
            // Nhưng nhân viên vẫn xử lý được đơn hàng
            Assert.Contains("Employee", TestHelper.RolesOf(typeof(OrderController), nameof(OrderController.Confirm)));
        }
    }
}
