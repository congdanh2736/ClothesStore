// [THÊM MỚI] Test case TC01, TC02, TC03, TC04, TC05 - Đăng ký / đăng nhập
// Chạy: Visual Studio -> Test -> Test Explorer -> Run All
using ClothesStore.Api.DTOs.Auth;
using ClothesStore.Api.Interface.Services;
using ClothesStore.Api.Validators.Auth;
using Microsoft.EntityFrameworkCore;

namespace ClothesStore.Tests
{
    public class DangKyDangNhapTests
    {
        [Fact(DisplayName = "TC01 - Đăng ký: tạo tài khoản, đăng nhập được, hạng Đồng")]
        public async Task TC01_DangKy_ThanhCong()
        {
            using var sp = TestHelper.BuildServices();
            SampleData.Create(sp.Db());
            var auth = sp.Get<IAuthService>();

            var (success, error, data) = await auth.RegisterAsync(new RegisterDto
            { Email = "khachmoi@test.vn", Password = "Test@123", FirstName = "Trần", LastName = "Bình" });

            Assert.True(success, error);
            var customer = await sp.Db().Customers.Include(c => c.MembershipTier).Include(c => c.Cart).SingleAsync(c => c.Id == data!.Id);
            Assert.Equal("Đồng", customer.MembershipTier!.TierName);
            Assert.NotNull(customer.Cart);

            // Đăng ký xong đăng nhập được ngay
            var login = await auth.LoginAsync(new LoginDto { Email = "khachmoi@test.vn", Password = "Test@123" });
            Assert.True(login.Success);
            Assert.Equal(customer.Id, login.Data!.CustomerId);
        }

        [Fact(DisplayName = "TC02 - Đăng ký với email đã có: báo lỗi, không tạo tài khoản")]
        public async Task TC02_DangKy_EmailDaCo()
        {
            using var sp = TestHelper.BuildServices();
            SampleData.Create(sp.Db());
            var auth = sp.Get<IAuthService>();
            var dto = new RegisterDto { Email = "khachhang001@clothesstore.vn", Password = "Khach@123", FirstName = "A", LastName = "B" };
            await auth.RegisterAsync(dto);
            var customersBefore = await sp.Db().Customers.CountAsync();

            var (success, error, _) = await auth.RegisterAsync(dto);

            Assert.False(success);
            Assert.False(string.IsNullOrEmpty(error));
            Assert.Equal(customersBefore, await sp.Db().Customers.CountAsync());
            Assert.Equal(1, await sp.Db().Users.CountAsync(u => u.Email == dto.Email));
        }

        [Fact(DisplayName = "TC03 - Đăng ký mật khẩu yếu \"abc\": báo lỗi mật khẩu")]
        public async Task TC03_DangKy_MatKhauYeu()
        {
            var dto = new RegisterDto { Email = "yeu@test.vn", Password = "abc", FirstName = "A", LastName = "B" };

            // Lớp 1: FluentValidation chặn ngay khi gọi API
            var validation = new RegisterValidator().Validate(dto);
            Assert.False(validation.IsValid);
            Assert.Contains(validation.Errors, e => e.PropertyName == nameof(RegisterDto.Password));

            // Lớp 2: Identity cũng không cho tạo tài khoản
            using var sp = TestHelper.BuildServices();
            SampleData.Create(sp.Db());
            var (success, error, _) = await sp.Get<IAuthService>().RegisterAsync(dto);
            Assert.False(success);
            Assert.False(string.IsNullOrEmpty(error));
            Assert.Equal(0, await sp.Db().Users.CountAsync());
        }

        [Fact(DisplayName = "TC04 - Đăng nhập đúng: trả token và tên khách")]
        public async Task TC04_DangNhap_Dung()
        {
            using var sp = TestHelper.BuildServices();
            SampleData.Create(sp.Db());
            var auth = sp.Get<IAuthService>();
            await auth.RegisterAsync(new RegisterDto { Email = "khachhang001@clothesstore.vn", Password = "Khach@123", FirstName = "Nguyễn", LastName = "Văn A" });

            var (success, _, data) = await auth.LoginAsync(new LoginDto { Email = "khachhang001@clothesstore.vn", Password = "Khach@123" });

            Assert.True(success);
            Assert.False(string.IsNullOrEmpty(data!.Token));
            Assert.Equal("Nguyễn Văn A", data.FullName);
            Assert.Contains("Customer", data.Roles);
        }

        [Fact(DisplayName = "TC05 - Đăng nhập sai mật khẩu: báo \"Email hoặc mật khẩu không đúng.\"")]
        public async Task TC05_DangNhap_SaiMatKhau()
        {
            using var sp = TestHelper.BuildServices();
            SampleData.Create(sp.Db());
            var auth = sp.Get<IAuthService>();
            await auth.RegisterAsync(new RegisterDto { Email = "khachhang001@clothesstore.vn", Password = "Khach@123", FirstName = "A", LastName = "B" });

            var (success, error, data) = await auth.LoginAsync(new LoginDto { Email = "khachhang001@clothesstore.vn", Password = "sai123" });

            Assert.False(success);
            Assert.Null(data);
            Assert.Equal("Email hoặc mật khẩu không đúng.", error);
        }

        // ============================================================ PHÂN QUYỀN
    }
}
