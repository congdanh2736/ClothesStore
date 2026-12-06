# ClothesStore – Hệ thống thương mại điện tử thời trang

> Đồ án môn **Công nghệ .NET** – Nhóm **NoBugNoLife**

ClothesStore là website bán quần áo cho một chuỗi cửa hàng thời trang, mô phỏng theo mô hình kinh doanh thực tế. Hệ thống gồm:

- **Backend**: ASP.NET Core Web API (.NET 10), kiến trúc nhiều lớp Controller → Service → Repository, cơ sở dữ liệu SQL Server với **27 bảng nghiệp vụ** chia thành 5 nhóm.
- **Frontend**: HTML/CSS/JavaScript thuần (không framework), chạy chung địa chỉ với API, có 2 phần: **trang cửa hàng** cho khách và **trang quản trị** cho nhân viên/quản lý.
- **Chatbot tư vấn**: mô hình nhận diện ý định do nhóm **tự huấn luyện bằng ML.NET**, không gọi API bên ngoài.

---

## Mục lục

1. [Tính năng chính](#tính-năng-chính)
2. [Công nghệ sử dụng](#công-nghệ-sử-dụng)
3. [Cấu trúc thư mục](#cấu-trúc-thư-mục)
4. [Hướng dẫn cài đặt và chạy](#hướng-dẫn-cài-đặt-và-chạy)
5. [Tài khoản mẫu](#tài-khoản-mẫu)
6. [Các trang giao diện](#các-trang-giao-diện)
7. [API](#api)
8. [Chatbot tư vấn](#chatbot-tư-vấn)
9. [Kiểm thử](#kiểm-thử)
10. [Cơ sở dữ liệu (27 bảng)](#danh-sách-các-nhóm-và-bảng)
11. [Thành viên nhóm](#thành-viên-nhóm)

---

## Tính năng chính

### Trang cửa hàng (khách hàng)

- Xem sản phẩm theo danh mục, bộ sưu tập; xem chi tiết sản phẩm, chọn màu/size, tra bảng size.
- Giỏ hàng, đặt hàng, áp mã khuyến mãi, chọn phương thức thanh toán (COD, Momo, VNPay, chuyển khoản, tiền mặt).
- Tài khoản cá nhân: sổ địa chỉ, lịch sử đơn hàng, sản phẩm yêu thích, đánh giá sản phẩm, gửi yêu cầu đổi/trả.
- Tích điểm thành viên (10.000đ = 1 điểm) và xét hạng Đồng / Bạc / Vàng / VIP.
- Xem danh sách chi nhánh cửa hàng và chương trình khuyến mãi.
- Chatbot tư vấn size, phối đồ, tìm sản phẩm, kiểm tra còn hàng, tra cứu đơn hàng.

### Trang quản trị (Admin / Nhân viên)

- **Dashboard** tổng quan doanh thu, đơn hàng.
- **Danh mục sản phẩm**: danh mục, bộ sưu tập/công nghệ vải, sản phẩm, biến thể (SKU), hình ảnh, bảng size.
- **Khách hàng**: danh sách, chi tiết khách hàng, hạng thành viên.
- **Nhân viên**: quản lý tài khoản nhân viên theo cửa hàng.
- **Bán hàng**: đơn hàng, khuyến mãi, vận chuyển, yêu cầu đổi/trả.
- **Chuỗi cửa hàng**: chi nhánh, tồn kho theo cửa hàng, thống kê theo ngày và theo mặt hàng.
- **Chatbot**: thống kê, lịch sử hội thoại, quản lý câu huấn luyện và huấn luyện lại mô hình ngay trên web.

### Nghiệp vụ tự động phía server

- Trừ/hoàn tồn kho khi đặt, hủy, trả hàng.
- Tự cập nhật thống kê cửa hàng (doanh thu, số đơn, số lượng bán, hoàn trả).
- Cộng/trừ điểm thưởng và xét hạng thành viên.
- Phân quyền theo vai trò `Admin`, `Employee`, `Customer` bằng JWT.

---

## Công nghệ sử dụng

| Thành phần | Công nghệ |
|---|---|
| Nền tảng | .NET 10, ASP.NET Core Web API |
| Cơ sở dữ liệu | SQL Server (mặc định LocalDB), Entity Framework Core 10 (Code First, Migrations) |
| Xác thực & phân quyền | ASP.NET Core Identity, JWT Bearer |
| Ánh xạ dữ liệu | AutoMapper |
| Kiểm tra dữ liệu đầu vào | FluentValidation |
| Tài liệu API | Swagger (Swashbuckle) |
| Chatbot | ML.NET (phân loại văn bản `SdcaMaximumEntropy`) |
| Frontend | HTML, CSS, JavaScript (ES Modules) |
| Kiểm thử | xUnit, Moq |

---

## Cấu trúc thư mục

```
ClothesStore.Api/                       (thư mục gốc, chứa file solution)
├── ClothesStore.slnx                   File solution (mở bằng Visual Studio 2022 17.13+ / VS 2026)
├── ClothesStore.Api/                   Project chính: Web API + giao diện
│   ├── Controllers/                    Nhận request, trả response (mỗi bảng 1 controller)
│   ├── Services/                       Xử lý nghiệp vụ
│   │   └── Chatbot/                    Chuẩn hóa câu, tách thực thể, tư vấn size, huấn luyện lại mô hình
│   ├── Repositories/                   Truy vấn database qua EF Core
│   ├── Interface/                      Interface của Service và Repository
│   ├── Models/                         Entity ánh xạ với bảng trong database
│   ├── DTOs/                           Dữ liệu trao đổi giữa client và server
│   ├── Validators/                     Luật kiểm tra dữ liệu (FluentValidation)
│   ├── Mappings/                       Cấu hình AutoMapper
│   ├── Middleware/                     Xử lý lỗi toàn cục (ExceptionMiddleware)
│   ├── Common/                         Hằng số nghiệp vụ, role, các seeder tạo dữ liệu ban đầu
│   ├── Data/
│   │   ├── ApplicationDbContext.cs     DbContext
│   │   └── SeedData/                   Dữ liệu mẫu dạng JSON (nhúng vào .dll khi build)
│   ├── Migrations/                     Lịch sử migration EF Core
│   ├── MLModels/intent-model.zip       Mô hình chatbot đã huấn luyện
│   ├── wwwroot/                        Giao diện web
│   │   ├── index.html                  Trang gốc, tự chuyển tới shop hoặc admin
│   │   ├── shop/                       Trang cửa hàng cho khách
│   │   ├── admin/                      Trang quản trị
│   │   └── assets/                     CSS, JS dùng chung (core, component), hình ảnh
│   ├── appsettings.json                Chuỗi kết nối, cấu hình JWT
│   └── Program.cs                      Đăng ký dịch vụ và cấu hình pipeline
├── ClothesStore.ChatbotTrainner/       Console app huấn luyện mô hình chatbot
│   └── Data/                           intents.csv (dữ liệu train), test_viet_tay.csv (câu kiểm tra)
├── ClothesStore.Tests/                 Unit test (xUnit + Moq)
└── TaiLieu/                            Tài liệu, nội dung slide thuyết trình
```

---

## Hướng dẫn cài đặt và chạy

### 1. Yêu cầu

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server hoặc **SQL Server Express LocalDB** (cài kèm Visual Studio, workload *ASP.NET and web development*)
- Visual Studio 2022 (17.13 trở lên) / Visual Studio 2026, hoặc VS Code + C# Dev Kit
- (Tùy chọn) công cụ EF Core CLI nếu chạy bằng dòng lệnh: `dotnet tool install --global dotnet-ef`

### 2. Lấy mã nguồn

```bash
git clone <đường-dẫn-repo>
cd ClothesStore.Api
```

### 3. Cấu hình kết nối database

Mặc định project dùng LocalDB, mở `ClothesStore.Api/appsettings.json`:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=ClothesStoreDb;TrustServerCertificate=true;Integrated Security=true;"
}
```

Nếu dùng SQL Server khác, sửa lại `Server=...` cho đúng máy của bạn (ví dụ `Server=.\\SQLEXPRESS` hoặc `Server=localhost`).

### 4. Tạo database và dữ liệu mẫu

**Cách 1 – Visual Studio:** mở `ClothesStore.slnx`, chọn *Tools → NuGet Package Manager → Package Manager Console*, chọn Default project là `ClothesStore.Api` rồi gõ:

```powershell
Update-Database
```

**Cách 2 – Dòng lệnh:**

```bash
dotnet ef database update --project ClothesStore.Api
```

Lệnh này sẽ tạo database `ClothesStoreDb` và tự thêm **dữ liệu mẫu** (khoảng 55.000 dòng: sản phẩm, khách hàng, đơn hàng, tồn kho, thống kê...). Ngày giờ trong dữ liệu mẫu được dời sao cho ngày gần nhất trùng với hôm nay, nên các biểu đồ "7 ngày / 30 ngày qua" luôn có số liệu.

> Muốn làm mới dữ liệu từ đầu: `Drop-Database` rồi `Update-Database` (hoặc `dotnet ef database drop` rồi `dotnet ef database update`).
>
> Nếu quên bước này, khi chạy ứng dụng lần đầu chương trình vẫn tự tạo role, tài khoản admin và dữ liệu mẫu (database phải được tạo bằng migration trước).

### 5. Chạy ứng dụng

**Visual Studio:** đặt `ClothesStore.Api` làm Startup Project, chọn profile `https` rồi nhấn **F5**.

**Dòng lệnh:**

```bash
dotnet run --project ClothesStore.Api --launch-profile https
```

Sau khi chạy, truy cập:

| Trang | Địa chỉ |
|---|---|
| Trang gốc (tự chuyển trang) | https://localhost:7027/ |
| Cửa hàng | https://localhost:7027/shop/index.html |
| Đăng nhập quản trị | https://localhost:7027/admin/login.html |
| Swagger (tài liệu API) | https://localhost:7027/swagger |

Profile `http` chạy ở `http://localhost:5070`.

---

## Tài khoản mẫu

| Vai trò | Email | Mật khẩu |
|---|---|---|
| Admin (Quản lý) | `admin@clothesstore.com` | `Admin@123456` |
| Nhân viên | `nhanvien001@clothesstore.vn` … `nhanvien100@clothesstore.vn` | `NhanVien@123` |
| Khách hàng | `khachhang001@clothesstore.vn` … `khachhang100@clothesstore.vn` | `Khach@123` |

> Các tài khoản này chỉ dùng để chạy thử và demo.

---

## Các trang giao diện

### Cửa hàng – `wwwroot/shop/`

| Trang | File |
|---|---|
| Trang chủ | `index.html` |
| Danh sách / chi tiết sản phẩm | `products.html`, `product.html` |
| Giỏ hàng, thanh toán, đặt hàng thành công | `cart.html`, `checkout.html`, `order-success.html` |
| Khuyến mãi, hệ thống cửa hàng | `promotions.html`, `stores.html` |
| Đăng nhập, đăng ký | `login.html`, `register.html` |
| Tài khoản: thông tin, địa chỉ, đơn hàng, điểm thưởng, yêu thích, đánh giá, đổi/trả | `account/*.html` |

### Quản trị – `wwwroot/admin/`

| Nhóm | Trang |
|---|---|
| Chung | `login.html`, `dashboard.html` |
| Sản phẩm (`catalog/`) | danh mục, bộ sưu tập, sản phẩm, chi tiết sản phẩm, bảng size |
| Khách hàng (`customers/`) | khách hàng, chi tiết khách hàng, hạng thành viên |
| Nhân viên (`employees/`) | nhân viên |
| Bán hàng (`sales/`) | đơn hàng, chi tiết đơn, khuyến mãi, vận chuyển, đổi/trả |
| Cửa hàng (`stores/`) | chi nhánh, tồn kho, thống kê |
| Chatbot (`chatbot/`) | tổng quan, lịch sử hội thoại, huấn luyện |

Phần dùng chung của frontend (gọi API, lưu token, cấu hình đường dẫn, component, CSS) nằm trong `wwwroot/assets/`; khung trang admin (sidebar, topbar) nằm trong `wwwroot/admin/partials/` và `admin/js/layout.js`.

---

## API

Toàn bộ API có tiền tố `/api/<Tên controller>` và được mô tả đầy đủ trên **Swagger**.

Gọi API cần đăng nhập:

1. Gọi `POST /api/Auth/login` với `{ "email": "...", "password": "..." }` để lấy token.
2. Trên Swagger bấm **Authorize**, nhập token. Khi gọi bằng code, gửi header `Authorization: Bearer <token>`.

| Nhóm | Controller |
|---|---|
| Xác thực | `Auth` (đăng ký, đăng nhập) |
| Khách hàng & phân quyền | `Customer`, `Address`, `MembershipTier`, `Employee`, `LoyaltyTransaction` |
| Sản phẩm | `Category`, `CollectionTech`, `Product`, `ProductVariant`, `ProductImage`, `SizeChart` |
| Mua sắm | `Cart`, `Wishlist`, `Review`, `ReturnRequest` |
| Đơn hàng & thanh toán | `Promotion`, `Order`, `OrderItem`, `PaymentTransaction`, `Shipment` |
| Cửa hàng & tồn kho | `Store`, `StoreStock`, `StoreDailyStat`, `StoreItemStat` |
| Chatbot | `Chatbot` (hỏi đáp, đánh giá câu trả lời), `ChatbotAdmin` (thống kê, dữ liệu huấn luyện, train lại) |

**Phân quyền:** `Admin` có toàn quyền; `Employee` xem và xử lý nghiệp vụ hằng ngày; `Customer` chỉ thao tác trên dữ liệu của chính mình. Lỗi được trả về thống nhất qua `ExceptionMiddleware`.

---

## Chatbot tư vấn

Chatbot không dùng API bên ngoài: nhóm tự tạo dữ liệu và huấn luyện mô hình phân loại ý định bằng **ML.NET**.

**Cách hoạt động:**

1. Câu hỏi của khách được chuẩn hóa (chữ thường, bỏ dấu, xử lý viết tắt như "ko", "sz").
2. Mô hình `MLModels/intent-model.zip` đoán **ý định** (intent) của câu.
3. Tách các thông tin trong câu (chiều cao, cân nặng, màu, danh mục, cửa hàng, mã đơn...).
4. Tra cứu database để trả lời: gợi ý sản phẩm, tư vấn size, kiểm tra tồn kho, tra đơn hàng...
5. Khi mô hình không đủ chắc chắn, bot dùng từ khóa để đoán; không có file mô hình thì bot vẫn chạy được.

**13 intent:** tìm sản phẩm, tư vấn size, tư vấn theo dịp, thời tiết/chất liệu, phối đồ, khuyến mãi, còn hàng, cửa hàng, chính sách, đơn hàng, chào hỏi, cảm ơn/tạm biệt, ngoài phạm vi.

**Huấn luyện lại mô hình** (2 cách):

- **Trên web:** vào *Admin → Chatbot → Huấn luyện*, thêm câu mẫu hoặc gán intent đúng cho câu bot trả lời sai trong lịch sử hội thoại, rồi bấm huấn luyện lại (chỉ Admin).
- **Bằng console:** chạy project `ClothesStore.ChatbotTrainner`:

  ```bash
  dotnet run --project ClothesStore.ChatbotTrainner
  ```

  Chương trình đọc `Data/intents.csv`, chia 80/20 để đánh giá, kiểm tra thêm bằng câu viết tay `Data/test_viet_tay.csv`, rồi train lại trên toàn bộ dữ liệu và ghi đè `ClothesStore.Api/MLModels/intent-model.zip`. Server tự nạp mô hình mới mà không cần khởi động lại.

Ví dụ gọi API:

```http
POST /api/Chatbot/ask
Content-Type: application/json

{ "message": "cao 1m70 nặng 65kg mặc áo thun size gì", "context": null }
```

---

## Kiểm thử

Project `ClothesStore.Tests` dùng xUnit + Moq, hiện có test cho nghiệp vụ đổi/trả hàng (`ReturnRequestService`, `ReturnRequestController`).

```bash
dotnet test
```

---

## Danh sách các nhóm và bảng

Cơ sở dữ liệu gồm 27 bảng nghiệp vụ, chia thành 5 nhóm (chưa tính các bảng của ASP.NET Identity và các bảng lưu lịch sử chat, câu huấn luyện, lần huấn luyện của chatbot).

### Nhóm 1: Khách hàng và Phân quyền (5 bảng)

1. `Customer` (Khách hàng): Lưu thông tin người dùng mua hàng.
2. `Address` (Sổ địa chỉ): Khách hàng có thể lưu nhiều địa chỉ (nhà riêng, công ty).
3. `Membership_Tier` (Hạng thành viên): Chính sách tích lũy điểm lên hạng (Đồng, Bạc, Vàng, VIP).
4. `Employee` (Nhân viên): Tài khoản cho nhân viên quản trị website hoặc nhân viên trực tại cửa hàng vật lý.
5. `Loyalty_Transaction` (Lịch sử điểm thưởng): Ghi log từng lần cộng/trừ điểm của khách hàng (mua hàng, đổi voucher, hoàn trả...), làm căn cứ để tính tổng điểm và xét lên hạng thành viên.

### Nhóm 2: Sản phẩm và Phân loại (7 bảng)

6. `Category` (Danh mục): Phân cấp danh mục (Quần áo, Áo thun, Phụ kiện...).
7. `Collection_Tech` (Bộ sưu tập và Công nghệ): Quản lý các dòng vải (AirDry, FlexFit) hoặc bộ sưu tập (Minimalist).
8. `Product` (Sản phẩm chung): Thông tin gốc của sản phẩm.
9. `Product_Collection` (Bảng trung gian): Liên kết nhiều-nhiều giữa `Product` và `Collection_Tech`.
10. `Product_Variant` (Phiên bản - SKU): Cụ thể hóa màu sắc và kích cỡ (ví dụ: áo đen size M, áo trắng size L).
11. `Product_Image` (Hình ảnh sản phẩm): Quản lý hình ảnh đa góc độ của từng sản phẩm.
12. `Size_Chart` (Bảng size): Định nghĩa số đo chuẩn theo từng danh mục (category), giúp khách tra cứu size trước khi mua, giảm tỷ lệ đổi trả do sai kích cỡ.

### Nhóm 3: Tương tác mua sắm (6 bảng)

13. `Cart` (Giỏ hàng): Lưu phiên giỏ hàng của người dùng đang thao tác.
14. `Cart_Item` (Chi tiết giỏ): Các sản phẩm (variant) và số lượng đang nằm trong giỏ hàng.
15. `Wishlist` (Sản phẩm yêu thích): Người dùng lưu lại các mẫu sản phẩm ưng ý để mua sau.
16. `Review` (Đánh giá): Khách hàng phản hồi, chấm điểm (1-5 sao) kèm bình luận sau khi mua.
17. `Return_Request` (Yêu cầu đổi/trả): Ghi nhận yêu cầu đổi/trả hàng của khách theo từng đơn hàng, kèm lý do và trạng thái xử lý.
18. `Return_Item` (Chi tiết đổi/trả): Các sản phẩm cụ thể trong một yêu cầu đổi/trả, gồm số lượng, tình trạng hàng và số tiền hoàn lại.

### Nhóm 4: Đơn hàng và Thanh toán (5 bảng)

19. `Promotion` (Khuyến mãi/Voucher): Quản lý mã giảm giá (ví dụ: SALE10K, FREESHIP), hạn mức, ngày hiệu lực.
20. `Order` (Đơn hàng): Thông tin hóa đơn tổng.
21. `Order_Item` (Chi tiết đơn hàng): Các món hàng cụ thể trong đơn.
22. `Payment_Transaction` (Giao dịch thanh toán): Lưu log từ cổng thanh toán (Momo, VNPay, COD...) gồm mã giao dịch đối soát và trạng thái.
23. `Shipment` (Vận chuyển): Quản lý thông tin giao hàng của đơn (đơn vị vận chuyển, mã tracking, ngày gửi/nhận, trạng thái), tách biệt với luồng thanh toán.

### Nhóm 5: Chuỗi cửa hàng và Tồn kho (4 bảng)

24. `Store` (Cửa hàng): Thông tin các chi nhánh của chuỗi cửa hàng.
25. `Store_Stock` (Tồn kho theo cửa hàng): Quản lý số lượng tồn kho thực tế của từng `Product_Variant` tại từng `Store` (hỗ trợ mô hình Click & Collect).
26. `Store_Daily_Stat` (Thống kê tổng quan cửa hàng theo ngày): Tổng hợp số liệu đơn hàng và doanh thu theo từng ngày cho mỗi cửa hàng.
27. `Store_Item_Stat` (Thống kê mặt hàng theo cửa hàng): Tổng hợp số liệu bán hàng và hoàn trả theo từng variant tại mỗi cửa hàng.

---

## Sơ đồ ERD (Mermaid)

Sơ đồ dưới đây có thể được xem trực quan trên GitHub hoặc bằng cách dán đoạn mã vào [Mermaid Live Editor](https://mermaid.live/).

```mermaid
erDiagram
    MEMBERSHIP_TIER ||--o{ CUSTOMER : "has"
    CUSTOMER ||--o{ ADDRESS : "has"
    CUSTOMER ||--o| CART : "owns"
    CUSTOMER ||--o{ WISHLIST : "saves"
    CUSTOMER ||--o{ REVIEW : "writes"
    CUSTOMER ||--o{ ORDER : "places"
    CUSTOMER ||--o{ LOYALTY_TRANSACTION : "earns_spends"

    STORE ||--o{ EMPLOYEE : "employs"
    STORE ||--o{ STORE_STOCK : "holds"
    STORE ||--o{ STORE_DAILY_STAT : "generates_daily_stat"
    STORE ||--o{ STORE_ITEM_STAT : "generates_item_stat"

    CATEGORY ||--o{ PRODUCT : "contains"
    CATEGORY ||--o{ CATEGORY : "parent_of"
    CATEGORY ||--o{ SIZE_CHART : "defines"

    PRODUCT ||--|{ PRODUCT_VARIANT : "has_skus"
    PRODUCT ||--o{ PRODUCT_IMAGE : "has_images"
    PRODUCT ||--o{ PRODUCT_COLLECTION : "linked_via"
    COLLECTION_TECH ||--o{ PRODUCT_COLLECTION : "linked_via"
    PRODUCT ||--o{ WISHLIST : "added_to"
    PRODUCT ||--o{ REVIEW : "receives"

    PRODUCT_VARIANT ||--o{ STORE_STOCK : "stocked_as"
    PRODUCT_VARIANT ||--o{ CART_ITEM : "in_cart"
    PRODUCT_VARIANT ||--o{ ORDER_ITEM : "in_order"
    PRODUCT_VARIANT ||--o{ STORE_ITEM_STAT : "tracked_in_stat"

    CART ||--o{ CART_ITEM : "contains"

    PROMOTION ||--o{ ORDER : "applied_to"
    ADDRESS ||--o{ ORDER : "ships_to"

    ORDER ||--|{ ORDER_ITEM : "contains"
    ORDER ||--o| PAYMENT_TRANSACTION : "paid_via"
    ORDER ||--o| SHIPMENT : "shipped_via"
    ORDER ||--o{ RETURN_REQUEST : "has"

    RETURN_REQUEST ||--|{ RETURN_ITEM : "contains"
    ORDER_ITEM ||--o| RETURN_ITEM : "refers_to"

    %% Attributes

    MEMBERSHIP_TIER { int tier_id PK string name }
    CUSTOMER { int customer_id PK int tier_id FK string full_name }
    ADDRESS { int address_id PK int customer_id FK string full_address }
    EMPLOYEE { int employee_id PK int store_id FK string full_name }

    CATEGORY { int category_id PK int parent_id FK string name }
    COLLECTION_TECH { int collection_id PK string type string name }
    PRODUCT { int product_id PK int category_id FK string name }
    PRODUCT_COLLECTION { int product_id PK int collection_id PK }
    PRODUCT_IMAGE { int image_id PK int product_id FK string image_url }
    PRODUCT_VARIANT { int variant_id PK int product_id FK string color string size decimal price }

    STORE { int store_id PK string name string location }
    STORE_STOCK { int stock_id PK int store_id FK int variant_id FK int quantity }

    STORE_DAILY_STAT {
        int stat_id PK
        int store_id FK
        date stat_date
        int total_orders
        int completed_orders
        int canceled_orders
        decimal total_revenue
        int total_items_sold
    }
    STORE_ITEM_STAT {
        int stat_id PK
        int store_id FK
        int variant_id FK
        date stat_date
        int quantity_sold
        decimal total_revenue
        int return_quantity
    }

    CART { int cart_id PK int customer_id FK }
    CART_ITEM { int cart_item_id PK int cart_id FK int variant_id FK int quantity }
    WISHLIST { int wishlist_id PK int customer_id FK int product_id FK }
    REVIEW { int review_id PK int customer_id FK int product_id FK int rating }

    PROMOTION { int promo_id PK string code decimal discount_value }
    ORDER { int order_id PK int customer_id FK int address_id FK int promo_id FK decimal total_amount }
    ORDER_ITEM { int order_item_id PK int order_id FK int variant_id FK int quantity decimal price }
    PAYMENT_TRANSACTION { int transaction_id PK int order_id FK string payment_method string status }

    %% New tables

    RETURN_REQUEST {
        int return_id PK
        int order_id FK
        date request_date
        string reason
        string status
    }
    RETURN_ITEM {
        int return_item_id PK
        int return_id FK
        int order_item_id FK
        int quantity
        string condition
        decimal refund_amount
    }

    SHIPMENT {
        int shipment_id PK
        int order_id FK
        string carrier
        string tracking_number
        date shipped_date
        date delivered_date
        string status
    }

    SIZE_CHART {
        int size_chart_id PK
        int category_id FK
        string size_label
        string measurements
    }

    LOYALTY_TRANSACTION {
        int transaction_id PK
        int customer_id FK
        date txn_date
        int points_change
        string reason
    }
```

---

## Thành viên nhóm

**Nhóm NoBugNoLife**

| Thành viên | Phụ trách |
|---|---|
| Trương Công Danh | Phân hệ Thành viên |
| Nguyễn Văn Đạt | Phân hệ Khách hàng |
| Phạm Hữu Phú Khánh | Phân hệ Chi nhánh tồn kho |
| Võ Thành Tài | Phân hệ Sản phẩm |
| Lương Triệu Phát | Phân hệ Đơn hàng |
| Đỗ Hữu Đăng Khoa | Phân hệ Mua sắm |
