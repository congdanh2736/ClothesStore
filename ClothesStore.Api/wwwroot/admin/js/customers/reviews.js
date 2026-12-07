import { initAdminLayout } from "../layout.js";
import { reviewApi } from "../../../assets/js/api/reviewApi.js";
import { escapeHtml, formatDateTime, debounce } from "../../../assets/js/core/utils.js";
import { createDataTable } from "../../../assets/js/components/table.js";
import { confirmDialog } from "../../../assets/js/components/modal.js";
import { toast } from "../../../assets/js/components/toast.js";

const tableContainer = /** @type {HTMLDivElement} */ (document.getElementById("tableContainer"));
const paginationContainer = /** @type {HTMLDivElement} */ (document.getElementById("paginationContainer"));
const searchInput = /** @type {HTMLInputElement} */ (document.getElementById("searchInput"));
const ratingFilter = /** @type {HTMLSelectElement} */ (document.getElementById("ratingFilter"));
const btnReload = /** @type {HTMLButtonElement} */ (document.getElementById("btnReload"));

/** @type {any[]} */
let reviews = [];

function safeImageUrl(value) {
    const rawUrl = String(value ?? "").trim();
    if (!rawUrl || rawUrl.startsWith("//")) return "";
    try {
        const url = new URL(rawUrl, window.location.origin);
        return url.protocol === "http:" || url.protocol === "https:" ? url.href : "";
    } catch {
        return "";
    }
}

const table = createDataTable({
    container: tableContainer,
    paginationContainer,
    searchFields: ["id", "customerId", "customerName", "productId", "productName", "comment"],
    sortBy: (a, b) => new Date(b.createdAt) - new Date(a.createdAt),
    emptyText: "Chưa có đánh giá nào.",
    columns: [
        { key: "id", title: "Mã", width: "70px" },
        {
            key: "customerName", title: "Khách hàng",
            render: row => `<span class="fw-bold">${escapeHtml(row.customerName || `Khách #${row.customerId}`)}</span><div class="text-muted text-sm">KH #${row.customerId}</div>`
        },
        {
            key: "productName", title: "Sản phẩm",
            render: row => `<span class="fw-bold">${escapeHtml(row.productName || `Sản phẩm #${row.productId}`)}</span><div class="text-muted text-sm">SP #${row.productId}</div>`
        },
        {
            key: "rating", title: "Điểm", align: "center", width: "90px",
            render: row => `<span class="badge badge-warning">${row.rating} / 5 ★</span>`
        },
        {
            key: "isHidden", title: "Hiển thị", align: "center", width: "110px",
            render: row => row.isHidden
                ? `<span class="badge badge-danger">Đã ẩn</span>`
                : `<span class="badge badge-success">Đang hiển thị</span>`
        },
        {
            key: "comment", title: "Nhận xét",
            render: row => {
                const images = (row.imageUrls ?? []).map(safeImageUrl).filter(Boolean);
                const previews = images.length
                    ? `<div style="display:flex;gap:6px;margin-top:6px;flex-wrap:wrap">${images.map((url, index) => `<a href="${escapeHtml(url)}" target="_blank" rel="noopener noreferrer" aria-label="Mở ảnh đánh giá ${index + 1}"><img src="${escapeHtml(url)}" alt="Ảnh đánh giá ${index + 1}" loading="lazy" style="width:44px;height:44px;object-fit:cover;border-radius:6px;border:1px solid var(--color-border,#ddd)"></a>`).join("")}</div>`
                    : `<div class="text-muted text-sm">Không có ảnh đính kèm</div>`;
                return `<span>${escapeHtml(row.comment || "Không có nhận xét")}</span>${previews}`;
            }
        },
        { key: "createdAt", title: "Ngày gửi", width: "160px", render: row => formatDateTime(row.createdAt) }
    ],
    actions: [
        { label: "Ẩn", visible: row => !row.isHidden, onClick: row => setReviewVisibility(row, true) },
        { label: "Khôi phục", visible: row => row.isHidden, onClick: row => setReviewVisibility(row, false) },
        { label: "Xóa", danger: true, onClick: row => removeReview(row) }
    ]
});

function applyFilters() {
    const rating = Number(ratingFilter.value);
    table.setRows(rating ? reviews.filter(review => review.rating === rating) : reviews);
    if (searchInput.value.trim()) table.search(searchInput.value.trim());
}

async function loadReviews() {
    table.setLoading();
    try {
        reviews = await reviewApi.getAll();
        applyFilters();
    } catch (err) {
        table.setError(err.message || "Không tải được danh sách đánh giá.");
    }
}

async function removeReview(row) {
    const ok = await confirmDialog({
        title: "Xóa đánh giá",
        message: `Xóa đánh giá #${row.id} của ${row.customerName || `khách #${row.customerId}`} cho sản phẩm "${row.productName || `#${row.productId}`}"?`,
        confirmText: "Xóa đánh giá",
        danger: true
    });
    if (!ok) return;

    try {
        await reviewApi.adminRemove(row.id);
        toast.success("Đã xóa đánh giá.");
        await loadReviews();
    } catch (err) {
        toast.error(err.message || "Không xóa được đánh giá.");
    }
}

async function setReviewVisibility(row, isHidden) {
    const actionText = isHidden ? "ẩn" : "khôi phục";
    const ok = await confirmDialog({
        title: isHidden ? "Ẩn đánh giá" : "Khôi phục đánh giá",
        message: `${isHidden ? "Ẩn" : "Cho hiển thị lại"} đánh giá #${row.id}? ${isHidden ? "Khách khác sẽ không nhìn thấy đánh giá này; tác giả vẫn thấy và điểm sao vẫn được tính." : "Đánh giá sẽ hiển thị lại với mọi người."}`,
        confirmText: isHidden ? "Ẩn đánh giá" : "Khôi phục",
        danger: isHidden
    });
    if (!ok) return;

    try {
        await reviewApi.setVisibility(row.id, isHidden);
        toast.success(`Đã ${actionText} đánh giá.`);
        await loadReviews();
    } catch (err) {
        toast.error(err.message || `Không thể ${actionText} đánh giá.`);
    }
}

if (await initAdminLayout({ title: "Đánh giá sản phẩm" })) {
    btnReload.addEventListener("click", loadReviews);
    ratingFilter.addEventListener("change", applyFilters);
    const onSearch = debounce(value => table.search(value), 300);
    searchInput.addEventListener("input", () => onSearch(searchInput.value));
    await loadReviews();
}
