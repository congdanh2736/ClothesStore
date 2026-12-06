// [THÊM MỚI] Hỗ trợ dùng chung cho các file test TC01 - TC26
using System.Reflection;
using ClothesStore.Api.Common;
using ClothesStore.Api.Data;
using ClothesStore.Api.Mappings;
using ClothesStore.Api.Models;
using ClothesStore.Api.Services.Chatbot;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.ML;

namespace ClothesStore.Tests
{
    /*
     * Dựng các service THẬT của project (Service + Repository + Identity) trên database ảo trong RAM (EF Core InMemory).
     * Mỗi test có 1 database riêng nên không ảnh hưởng nhau, cũng không đụng vào database SQL Server thật.
     */
    public static class TestHelper
    {
        public static ServiceProvider BuildServices(bool withChatbotModel = false)
        {
            var services = new ServiceCollection();
            var dbName = "ClothesStoreTest_" + Guid.NewGuid();

            services.AddLogging();
            services.AddMemoryCache();
            services.AddDbContext<ApplicationDbContext>(o => o
                .UseInMemoryDatabase(dbName)
                // Database ảo không có transaction -> bỏ qua cảnh báo (code vẫn chạy bình thường)
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

            // Cấu hình giống appsettings.json (chỉ phần JWT cần cho đăng nhập)
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = "Test-Key-For-Unit-Test-Minimum-32-Characters-Long",
                    ["Jwt:Issuer"] = "ClothesStore",
                    ["Jwt:Audience"] = "ClothesStoreUsers",
                })
                .Build());

            // Identity giống Program.cs (chỉ tắt bắt buộc ký tự đặc biệt)
            services.AddIdentityCore<ApplicationUser>(o => o.Password.RequireNonAlphanumeric = false)
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();

            services.AddAutoMapper(cfg => cfg.AddMaps(typeof(ReturnRequestProfile).Assembly));

            // Đăng ký mọi Repository / Service: class XxxService -> interface IXxxService (giống các dòng AddScoped trong Program.cs)
            var types = typeof(ApplicationDbContext).Assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract
                    && (t.Namespace == "ClothesStore.Api.Repositories" || t.Namespace == "ClothesStore.Api.Services"));
            foreach (var type in types)
                foreach (var itf in type.GetInterfaces().Where(i => i.Namespace?.StartsWith("ClothesStore.Api.Interface") == true))
                    services.AddScoped(itf, type);

            // Mô hình chatbot thật (MLModels/intent-model.zip được chép vào thư mục bin của project test)
            if (withChatbotModel)
                services.AddPredictionEnginePool<IntentInput, IntentPrediction>()
                    .FromFile(modelName: ChatIntents.ModelName, filePath: ModelPath, watchForChanges: false);

            var provider = services.BuildServiceProvider();
            var roles = provider.GetRequiredService<RoleManager<IdentityRole>>();
            foreach (var role in new[] { "Customer", "Employee", "Admin" })
                roles.CreateAsync(new IdentityRole(role)).GetAwaiter().GetResult();
            return provider;
        }

        public static string ModelPath => Path.Combine(AppContext.BaseDirectory, "MLModels", "intent-model.zip");

        /// <summary>Tìm file dữ liệu huấn luyện của project ClothesStore.ChatbotTrainner (cùng solution)</summary>
        public static string IntentsCsvPath
        {
            get
            {
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "ClothesStore.ChatbotTrainner", "Data", "intents.csv")))
                    dir = dir.Parent;
                return dir == null ? "" : Path.Combine(dir.FullName, "ClothesStore.ChatbotTrainner", "Data", "intents.csv");
            }
        }

        /// <summary>Các role được gọi 1 API (gộp [Authorize] của controller và của hàm)</summary>
        public static string[] RolesOf(Type controller, string action)
        {
            var attrs = controller.GetCustomAttributes<AuthorizeAttribute>()
                .Concat(controller.GetMethod(action)!.GetCustomAttributes<AuthorizeAttribute>());
            // Hàm có Roles riêng thì dùng của hàm (chặt hơn), không thì dùng của controller
            var roles = attrs.LastOrDefault(a => !string.IsNullOrEmpty(a.Roles))?.Roles ?? "";
            return roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        public const string UserId = "user-khach-1";

        public static async Task LinkCustomerToUserAsync(IServiceProvider sp, SampleData d)
        {
            var db = sp.Db();
            var customer = await db.Customers.SingleAsync(c => c.Id == d.Customer.Id);
            customer.ApplicationUserId = UserId;
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }

        /// <summary>Tạo sẵn 1 đơn đã giao thành công (Completed) của khách, mua biến thể M</summary>
        public static async Task<Order> CreateCompletedOrderAsync(IServiceProvider sp, SampleData d, int quantity, DateTime orderDate)
        {
            await LinkCustomerToUserAsync(sp, d);
            var db = sp.Db();
            var order = new Order
            {
                CustomerId = d.Customer.Id,
                AddressId = d.Address.Id,
                StoreId = d.Store.Id,
                OrderDate = orderDate,
                Status = OrderStatus.Completed,
                TotalAmount = 199000m * quantity,
                OrderItems = { new OrderItem { VariantId = d.VariantM.VariantId, Quantity = quantity, Price = 199000m } },
                PaymentTransaction = new PaymentTransaction { PaymentMethod = "COD", Status = PaymentStatus.Paid }
            };
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            return order;
        }

        public static T Get<T>(this IServiceProvider sp) where T : notnull => sp.GetRequiredService<T>();
        public static ApplicationDbContext Db(this IServiceProvider sp) => sp.GetRequiredService<ApplicationDbContext>();
    }

    /*
     * Dữ liệu mẫu dùng chung: 4 hạng thành viên, 1 khách có địa chỉ + giỏ hàng,
     * danh mục Áo Thun > Áo Thun Cổ Tròn (có bảng size), 1 sản phẩm 2 biến thể, 1 cửa hàng tồn kho 10 chiếc mỗi biến thể.
     */
    public class SampleData
    {
        public Customer Customer { get; private set; } = null!;
        public Address Address { get; private set; } = null!;
        public Store Store { get; private set; } = null!;
        public Product Product { get; private set; } = null!;
        public ProductVariant VariantM { get; private set; } = null!;   // Đen - M - 199.000đ
        public ProductVariant VariantL { get; private set; } = null!;   // Đen - L - 199.000đ
        public Category Category { get; private set; } = null!;

        public static SampleData Create(ApplicationDbContext db)
        {
            var d = new SampleData();
            db.MembershipTiers.AddRange(
                new MembershipTier { TierName = "Đồng", MinPoints = 0 },
                new MembershipTier { TierName = "Bạc", MinPoints = 1000 },
                new MembershipTier { TierName = "Vàng", MinPoints = 5000 },
                new MembershipTier { TierName = "VIP", MinPoints = 10000 });

            var parent = new Category { Name = "Áo Thun" };
            d.Category = new Category { Name = "Áo Thun Cổ Tròn", ParentCategory = parent };
            db.Categories.AddRange(parent, d.Category);
            db.SizeCharts.AddRange(
                new SizeChart { SizeLabel = "S", Measurements = "Cao 1m55-1m62 | Nặng 48-55kg", Category = d.Category },
                new SizeChart { SizeLabel = "M", Measurements = "Cao 1m62-1m68 | Nặng 55-62kg", Category = d.Category },
                new SizeChart { SizeLabel = "L", Measurements = "Cao 1m68-1m73 | Nặng 62-68kg", Category = d.Category },
                new SizeChart { SizeLabel = "XL", Measurements = "Cao 1m73-1m78 | Nặng 68-75kg", Category = d.Category });

            d.Product = new Product { Name = "Áo Thun Cổ Tròn Basic", Category = d.Category };
            d.VariantM = new ProductVariant { Product = d.Product, Color = "Đen", Size = "M", Price = 199000m };
            d.VariantL = new ProductVariant { Product = d.Product, Color = "Đen", Size = "L", Price = 199000m };
            db.ProductVariants.AddRange(d.VariantM, d.VariantL);

            d.Store = new Store { Name = "ClothesStore Quận 1", Location = "Quận 1, TP.HCM" };
            db.StoreStocks.AddRange(
                new StoreStock { Store = d.Store, ProductVariant = d.VariantM, Quantity = 10 },
                new StoreStock { Store = d.Store, ProductVariant = d.VariantL, Quantity = 10 });

            d.Customer = new Customer { FirstName = "Nguyễn", LastName = "An", Cart = new Cart() };
            d.Address = new Address { Street = "1 Lê Lợi", District = "Quận 1", City = "TP.HCM", Country = "Việt Nam", Customer = d.Customer };
            db.Addresses.Add(d.Address);

            db.SaveChanges();
            db.ChangeTracker.Clear();
            return d;
        }

        /// <summary>Thêm mã khuyến mãi</summary>
        public static Promotion AddPromotion(ApplicationDbContext db, string code, decimal value, DateTime start, DateTime end)
        {
            var promo = new Promotion { Code = code, DiscountValue = value, StartDate = start, EndDate = end };
            db.Promotions.Add(promo);
            db.SaveChanges();
            db.ChangeTracker.Clear();
            return promo;
        }

        /// <summary>Bỏ sản phẩm vào giỏ của khách</summary>
        public void AddToCart(ApplicationDbContext db, ProductVariant variant, int quantity)
        {
            var cart = db.Carts.Single(c => c.CustomerId == Customer.Id);
            db.CartItems.Add(new CartItem { CartId = cart.Id, VariantId = variant.VariantId, Quantity = quantity });
            db.SaveChanges();
            db.ChangeTracker.Clear();
        }

        public int StockOf(ApplicationDbContext db, ProductVariant variant)
            => db.StoreStocks.AsNoTracking().Single(s => s.StoreId == Store.Id && s.VariantId == variant.VariantId).Quantity;
    }
}
