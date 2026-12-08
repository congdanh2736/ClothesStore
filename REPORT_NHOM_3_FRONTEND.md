# Báo Cáo Tổng Hợp Công Việc Nhóm 3: Frontend & API Clients

**Dự án**: ClothesStore  
**Thời gian hoàn thành**: 22/10/2026  
**Nhánh thực hiện**: `Lam`

---

## 1. Tổng quan các nhiệm vụ đã thực hiện

### Nhóm nhiệm vụ 1: Module API Client
- **G3-API-01: API Client Đổi / Trả Hàng**
  - Tạo file `returnApi.js` sử dụng `http.js` (`get`, `post`, `patch`, `del`).
  - Hỗ trợ đầy đủ các hàm: `getAll`, `getById`, `getByOrder`, `getByCustomer`, `create`, `approve`, `reject`, `complete`, `remove`.
  - Cập nhật `dashboardApi.js` để tái sử dụng `returnApi.getAll()`, tránh định nghĩa trùng lặp mã nguồn mà vẫn giữ nguyên hoạt động của trang Dashboard.
- **G3-API-02: API Client Đánh Giá Sản Phẩm**
  - Tạo file `reviewApi.js` kết nối `ReviewController` (`/api/Review`).
  - Cung cấp: `getAll`, `getById`, `getByProduct`, `getProductSummary`, `getByCustomer`, `create`, `update`, `remove`.
- **G3-API-03: API Client Giỏ Hàng**
  - Tạo file `cartApi.js` kết nối `CartController` với route `/api/carts`.
  - Cung cấp: `getCart`, `addItem`, `updateQuantity`, `removeItem`, `clearCart`.
- **G3-API-04: API Client Danh Sách Yêu Thích**
  - Tạo file `wishlistApi.js` kết nối `WishlistController` (`/api/Wishlist`).
  - Cung cấp: `getAll`, `getByCustomer`, `check`, `toggle`, `create`, `remove`, `removeByCustomerAndProduct`.

### Nhóm nhiệm vụ 2: Module Giao Diện Đổi / Trả Hàng
- **G3-RETURN-01: Trang danh sách yêu cầu trả hàng (`admin/sales/returns.html` & `returns.js`)**
  - Nạp đúng 3 CSS chuẩn theo thứ tự: `base.css`, `components.css`, `admin.css`.
  - Khởi tạo qua `initAdminLayout({ title: "Đổi / trả hàng" })`.
  - Hiển thị bảng dữ liệu với `createDataTable`: Mã YC, Đơn hàng, Khách hàng, Ngày gửi, Tiền hoàn (format tiền tệ VNĐ), Trạng thái (badge màu tiếng Việt), Lý do.
  - Bộ lọc dropdown theo trạng thái (`Pending`, `Approved`, `Rejected`, `Completed`) kết hợp ô tìm kiếm tức thì có `debounce`.
  - Nút thao tác: "Chi tiết" mở trang chi tiết, nút "Xóa" chỉ hiển thị khi ở trạng thái hợp lệ (`Pending` hoặc `Rejected`) kèm hộp thoại xác nhận `confirmDialog`.
- **G3-RETURN-02: Trang chi tiết và xử lý yêu cầu (`admin/sales/return-detail.html` & `return-detail.js`)**
  - Đọc ID từ query param qua `getIdFromUrl()`; nếu thiếu hoặc sai ID thì hiển thị cảnh báo lỗi rõ ràng.
  - 4 thẻ thống kê số liệu đầu trang: Trạng thái, Tổng tiền hoàn dự kiến, Mã đơn hàng, Mã khách hàng.
  - Khối chi tiết: Lý do đổi trả và hộp thông báo trạng thái hướng dẫn nghiệp vụ tương ứng.
  - Bảng danh sách sản phẩm đổi trả (`renderTable`): Mã dòng, Tên sản phẩm, Phân loại màu/size, Tình trạng hàng, Số lượng trả, Tiền hoàn từng dòng.
  - Phân quyền thao tác nút bấm linh hoạt theo trạng thái:
    - Trạng thái `Pending`: Hiển thị "Duyệt yêu cầu", "Từ chối", "Xóa".
    - Trạng thái `Approved`: Hiển thị "Hoàn tất nhận hàng", "Từ chối".
    - Trạng thái `Rejected`: Hiển thị "Xóa".
    - Trạng thái `Completed`: Ẩn toàn bộ nút thay đổi, chỉ cho phép xem thông tin.
    - Mọi thao tác đều có xác nhận qua `confirmDialog` và thông báo phản hồi qua `toast`.

### Nhóm nhiệm vụ 3: Tích hợp và nghiệm thu (G3-QA-01)
- Toàn bộ 7 file JavaScript mới/sửa đổi đã được kiểm tra cú pháp với `node --check` -> **100% hợp lệ, không có lỗi cú pháp**.
- Toàn bộ hệ thống kiểm thử tự động backend được chạy lại với `dotnet test` -> **18/18 test cases ĐẠT**.
- Kiểm tra tính toàn vẹn quy ước: **Không sửa đổi** `core/`, `components/`, CSS chung, `layout.js` hay `sidebar.html`.

---

## 2. Chi tiết danh mục các file thay đổi

| STT | Tên file | Vị trí thư mục | Trạng thái | Mục đích |
|:---:|:---|:---|:---:|:---|
| 1 | `returnApi.js` | `wwwroot/assets/js/api/` | Thêm mới | API client cho nghiệp vụ đổi/trả hàng |
| 2 | `dashboardApi.js` | `wwwroot/assets/js/api/` | Chỉnh sửa | Tái sử dụng `returnApi.getAll()`, tránh trùng lặp |
| 3 | `reviewApi.js` | `wwwroot/assets/js/api/` | Thêm mới | API client cho đánh giá sản phẩm |
| 4 | `cartApi.js` | `wwwroot/assets/js/api/` | Thêm mới | API client cho giỏ hàng (`/api/carts`) |
| 5 | `wishlistApi.js` | `wwwroot/assets/js/api/` | Thêm mới | API client cho danh sách yêu thích |
| 6 | `returns.html` | `wwwroot/admin/sales/` | Thêm mới | Trang quản lý danh sách đổi/trả hàng |
| 7 | `returns.js` | `wwwroot/admin/js/sales/` | Thêm mới | Script điều khiển bảng danh sách và bộ lọc đổi/trả |
| 8 | `return-detail.html` | `wwwroot/admin/sales/` | Thêm mới | Trang chi tiết yêu cầu đổi/trả hàng |
| 9 | `return-detail.js` | `wwwroot/admin/js/sales/` | Thêm mới | Script chi tiết và các hành động Duyệt/Từ chối/Hoàn tất/Xóa |

---

## 3. Tình trạng và Báo cáo trục trặc

- **Không có trục trặc hay lỗi nào gây cản trở công việc.**
- Mã nguồn sạch sẽ, tuân thủ nghiêm ngặt quy định không sửa đổi các file dùng chung của Nhóm 1.
- Sẵn sàng để người dùng xem xét trước khi commit và push lên remote branch `Lam`.
