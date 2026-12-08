/*
 * ============================================================================
 *  orders.js  -  XỬ LÝ CHO TRANG admin/sales/orders.html   (Nhóm 4)
 * ============================================================================
 *
 *  Trang làm các việc:
 *    1. Tải danh sách đơn hàng và hiển thị bảng có tìm kiếm, lọc theo trạng thái
 *       đơn + trạng thái thanh toán, phân trang.
 *    2. Tự nhận tham số ?status=... trên URL (ví dụ từ trang Tổng quan chuyển sang).
 *    3. Nút thao tác: Xem (sang trang chi tiết), Xác nhận nhanh, Hủy đơn, Xóa (Admin).
 *    4. Nút "+ Tạo đơn hàng": tạo đơn trực tiếp cho khách, tự tải sổ địa chỉ theo khách.
 *
 *  Đường dẫn import: file này ở wwwroot/admin/js/sales/ -> "../../../" = wwwroot/
 * ============================================================================
 */

import { initAdminLayout, navigateAdmin } from "../layout.js";
import { orderApi } from "../../../assets/js/api/orderApi.js";
import { promotionApi } from "../../../assets/js/api/promotionApi.js";
import { customerApi, addressApi } from "../../../assets/js/api/customerApi.js";
import { isAdmin } from "../../../assets/js/core/auth.js";
import {
    ORDER_STATUS,
    ORDER_STATUS_LABELS,
    PAYMENT_STATUS_LABELS,
    SHIPMENT_STATUS,
    PAYMENT_METHOD_LABELS
} from "../../../assets/js/core/config.js";
import {
    escapeHtml,
    formatMoney,
    formatNumber,
    formatDate,
    formatDateTime,
    toDate,
    setLoading,
    getQueryParam,
    orderStatusBadge,
    paymentStatusBadge,
    paymentMethodText,
    debounce
} from "../../../assets/js/core/utils.js";
import { createDataTable } from "../../../assets/js/components/table.js";
import { openModal, confirmDialog } from "../../../assets/js/components/modal.js";
import { toast } from "../../../assets/js/components/toast.js";

/* ---------------------------------------------------------------------------
 * Lấy các thẻ HTML
 * ------------------------------------------------------------------------- */
const tableContainer = /** @type {HTMLDivElement} */ (document.getElementById("tableContainer"));
const paginationContainer = /** @type {HTMLDivElement} */ (document.getElementById("paginationContainer"));
const searchInput = /** @type {HTMLInputElement} */ (document.getElementById("searchInput"));
const statusFilter = /** @type {HTMLSelectElement} */ (document.getElementById("statusFilter"));
const paymentFilter = /** @type {HTMLSelectElement} */ (document.getElementById("paymentFilter"));
const btnAdd = /** @type {HTMLButtonElement} */ (document.getElementById("btnAdd"));
const btnReload = /** @type {HTMLButtonElement} */ (document.getElementById("btnReload"));

/** Đường dẫn trang chi tiết của một đơn hàng. @param {number} id */
const detailUrl = id => `order-detail.html?id=${id}`;

/* ---------------------------------------------------------------------------
 * BẢNG DANH SÁCH ĐƠN HÀNG
 * ------------------------------------------------------------------------- */
const table = createDataTable({
    container: tableContainer,
    paginationContainer,
    searchFields: ["id", "customerId", "customerName", "address", "promotionCode", "storeName", "trackingNumber"],
    sortBy: (a, b) => b.id - a.id,
    emptyText: "Chưa có đơn hàng nào.",
    columns: [
        {
            key: "id",
            title: "Mã đơn",
            width: "85px",
            render: row => `<a class="fw-bold" href="${detailUrl(row.id)}">#${row.id}</a>`
        },
        {
            key: "customerName",
            title: "Khách hàng & Giao nhận",
            render: row => `
                <a class="fw-bold" href="../customers/customer-detail.html?id=${row.customerId}">
                    ${escapeHtml(row.customerName || `Khách hàng #${row.customerId}`)}
                </a>
                <div class="text-muted text-sm">${escapeHtml(row.address || "—")}</div>`
        },
        {
            key: "orderDate",
            title: "Ngày đặt",
            width: "150px",
            render: row => formatDateTime(row.orderDate)
        },
        {
            key: "storeName",
            title: "Cửa hàng",
            render: row => row.storeName
                ? escapeHtml(row.storeName)
                : `<span class="text-muted">—</span>`
        },
        {
            key: "status",
            title: "Trạng thái",
            render: row => orderStatusBadge(row.status)
        },
        {
            key: "paymentStatus",
            title: "Thanh toán",
            render: row => `
                <div>${paymentStatusBadge(row.paymentStatus)}</div>
                <div class="text-muted text-sm">${escapeHtml(row.paymentMethod ? paymentMethodText(row.paymentMethod) : "")}</div>`
        },
        {
            key: "totalAmount",
            title: "Tổng tiền",
            align: "right",
            render: row => `
                <div class="fw-bold">${formatMoney(row.totalAmount)}</div>
                ${row.promotionCode ? `<div class="text-muted text-sm">KM: ${escapeHtml(row.promotionCode)}</div>` : ""}`
        }
    ],
    actions: [
        { label: "Xem", onClick: row => { navigateAdmin(detailUrl(row.id)); } },
        {
            label: "Xác nhận",
            visible: row => row.status === ORDER_STATUS.PENDING,
            onClick: row => confirmOrder(row)
        },
        {
            label: "Hủy",
            danger: true,
            visible: row =>
                row.status === ORDER_STATUS.PENDING
                || row.status === ORDER_STATUS.CONFIRMED
                || (row.status === ORDER_STATUS.SHIPPING && row.shipmentStatus === SHIPMENT_STATUS.FAILED),
            onClick: row => cancelOrder(row)
        },
        {
            label: "Xóa",
            danger: true,
            visible: row => isAdmin() && row.status === ORDER_STATUS.CANCELLED,
            onClick: row => removeOrder(row)
        }
    ]
});

/* ---------------------------------------------------------------------------
 * BỘ LỌC TRẠNG THÁI
 * ------------------------------------------------------------------------- */

/** Đổ danh sách lựa chọn vào 2 ô lọc trạng thái. */
function initFilterOptions() {
    statusFilter.innerHTML = `<option value="">Tất cả trạng thái</option>` +
        Object.entries(ORDER_STATUS_LABELS)
            .map(([value, info]) => `<option value="${escapeHtml(value)}">${escapeHtml(info.text)}</option>`)
            .join("");

    paymentFilter.innerHTML = `<option value="">Tất cả thanh toán</option>` +
        Object.entries(PAYMENT_STATUS_LABELS)
            .map(([value, info]) => `<option value="${escapeHtml(value)}">${escapeHtml(info.text)}</option>`)
            .join("");

    // Nếu URL có ?status=Pending (ví dụ bấm từ trang Tổng quan) thì chọn sẵn
    const urlStatus = getQueryParam("status");
    if (urlStatus && ORDER_STATUS_LABELS[urlStatus]) {
        statusFilter.value = urlStatus;
    }
}

/** Áp dụng kết hợp cả 2 ô lọc trạng thái đơn + trạng thái thanh toán. */
function applyFilters() {
    const statusVal = statusFilter.value;
    const paymentVal = paymentFilter.value;

    if (!statusVal && !paymentVal) {
        table.setFilter(null);
        return;
    }

    table.setFilter(row => {
        if (statusVal && row.status !== statusVal) return false;
        if (paymentVal && row.paymentStatus !== paymentVal) return false;
        return true;
    });
}

/* ---------------------------------------------------------------------------
 * TẢI DỮ LIỆU
 * ------------------------------------------------------------------------- */

/** @param {{ keepPage?: boolean }} [options] */
async function loadOrders({ keepPage = false } = {}) {
    table.setLoading();
    try {
        const rows = await orderApi.getAll();
        table.setRows(rows, { keepPage });
    } catch (err) {
        table.setError(err.message);
    }
}

/* ---------------------------------------------------------------------------
 * CÁC THAO TÁC NHANH TRÊN DÒNG (XÁC NHẬN / HỦY / XÓA)
 * ------------------------------------------------------------------------- */

/** @param {any} row */
async function confirmOrder(row) {
    const ok = await confirmDialog({
        title: `Xác nhận đơn hàng #${row.id}`,
        message: `Xác nhận đơn hàng #${row.id} của khách "${row.customerName}" (${formatMoney(row.totalAmount)})?`,
        confirmText: "Xác nhận"
    });
    if (!ok) return;

    try {
        await orderApi.confirm(row.id);
        toast.success(`Đã xác nhận đơn hàng #${row.id}.`);
        await loadOrders({ keepPage: true });
    } catch (err) {
        toast.error(err.message);
    }
}

/** @param {any} row */
async function cancelOrder(row) {
    const ok = await confirmDialog({
        title: `Hủy đơn hàng #${row.id}`,
        message: `Hủy đơn hàng #${row.id} của khách "${row.customerName}"?\nTồn kho sẽ được hoàn lại tự động.`,
        confirmText: "Hủy đơn",
        danger: true
    });
    if (!ok) return;

    try {
        await orderApi.cancel(row.id);
        toast.success(`Đã hủy đơn hàng #${row.id}.`);
        await loadOrders({ keepPage: true });
    } catch (err) {
        toast.error(err.message);
    }
}

/** @param {any} row */
async function removeOrder(row) {
    const ok = await confirmDialog({
        title: `Xóa đơn hàng #${row.id}`,
        message: `Xóa vĩnh viễn đơn hàng đã hủy #${row.id}?\nThao tác này không thể hoàn tác.`,
        confirmText: "Xóa",
        danger: true
    });
    if (!ok) return;

    try {
        await orderApi.remove(row.id);
        toast.success(`Đã xóa đơn hàng #${row.id}.`);
        await loadOrders({ keepPage: true });
    } catch (err) {
        toast.error(err.message);
    }
}

/* ---------------------------------------------------------------------------
 * HỖ TRỢ TÌM KIẾM KHÔNG DẤU & COMBOBOX TÌM KIẾM
 * ------------------------------------------------------------------------- */

/** Chuẩn hóa chuỗi tiếng Việt về không dấu, chữ thường để tìm kiếm dễ dàng. @param {any} text */
function normalizeSearch(text) {
    return String(text ?? "")
        .normalize("NFD")
        .replace(/[\u0300-\u036f]/g, "")
        .replace(/đ/g, "d")
        .replace(/Đ/g, "D")
        .toLowerCase()
        .trim();
}

/**
 * Tạo ô nhập có danh sách gợi ý tìm kiếm (dùng cho Khách hàng, Cửa hàng, Sản phẩm).
 * @param {object} options
 * @param {HTMLElement} options.container
 * @param {string} [options.placeholder]
 * @param {Array<{ value: any, label: string, subLabel?: string, searchText?: string }>} options.items
 * @param {string} [options.emptyLabel]
 * @param {boolean} [options.allowEmpty]
 * @param {number} [options.maxRender]
 * @param {(value: any, item: any) => void} [options.onChange]
 */
function createSearchableCombo({
    container,
    placeholder = "Gõ để tìm...",
    items = [],
    emptyLabel = "-- Không chọn --",
    allowEmpty = false,
    maxRender = 50,
    onChange
}) {
    const normalizedItems = items.map(item => ({
        ...item,
        _normSearch: normalizeSearch(item.searchText ?? `${item.label} ${item.subLabel ?? ""}`)
    }));
    const normEmpty = normalizeSearch(emptyLabel);

    container.classList.add("combo");
    container.innerHTML = `
        <div class="combo-input-wrap">
            <input type="text" class="input" placeholder="${escapeHtml(placeholder)}" autocomplete="off">
            <button type="button" class="combo-clear" aria-label="Xóa lựa chọn" hidden>&times;</button>
        </div>
        <div class="combo-menu" hidden></div>
    `;

    const input = /** @type {HTMLInputElement} */ (container.querySelector("input"));
    const clearBtn = /** @type {HTMLButtonElement} */ (container.querySelector(".combo-clear"));
    const menu = /** @type {HTMLDivElement} */ (container.querySelector(".combo-menu"));

    /** @type {any} */ let selectedValue = null;
    /** @type {any} */ let selectedItem = null;
    /** @type {any[]} */ let renderedOptions = [];
    let activeIndex = -1;
    let isOpen = false;

    function getMatches(rawQuery) {
        const q = normalizeSearch(rawQuery);
        const tokens = q ? q.split(/\s+/) : [];
        const matched = tokens.length
            ? normalizedItems.filter(it => tokens.every(t => it._normSearch.includes(t)))
            : normalizedItems;

        const list = [];
        if (allowEmpty && (!tokens.length || tokens.every(t => normEmpty.includes(t)))) {
            list.push({ value: null, label: emptyLabel, subLabel: "", isEmptyOption: true });
        }
        list.push(...matched);
        return list;
    }

    function updateActiveHighlight() {
        const buttons = menu.querySelectorAll(".combo-option");
        buttons.forEach((btn, idx) => {
            btn.classList.toggle("is-active", idx === activeIndex);
            if (idx === activeIndex) {
                btn.scrollIntoView({ block: "nearest" });
            }
        });
    }

    function renderMenu(rawQuery) {
        const matches = getMatches(rawQuery);
        renderedOptions = matches.slice(0, maxRender);
        activeIndex = renderedOptions.length ? 0 : -1;

        if (!renderedOptions.length) {
            menu.innerHTML = `<div class="combo-empty">Không tìm thấy kết quả phù hợp.</div>`;
            return;
        }

        const optionsHtml = renderedOptions.map((opt, idx) => {
            const isSelected = opt.value === selectedValue && (opt.value !== null || (allowEmpty && selectedItem?.isEmptyOption));
            const sub = opt.subLabel ? `<span class="combo-option-sub">${escapeHtml(opt.subLabel)}</span>` : "";
            return `
                <button type="button" class="combo-option${idx === activeIndex ? " is-active" : ""}${isSelected ? " is-selected" : ""}" data-idx="${idx}">
                    <span>${escapeHtml(opt.label)}</span>
                    ${sub}
                </button>`;
        }).join("");

        const moreHtml = matches.length > maxRender
            ? `<div class="combo-empty">Đang hiện ${maxRender}/${matches.length} kết quả, hãy gõ thêm để thu hẹp...</div>`
            : "";

        menu.innerHTML = optionsHtml + moreHtml;
    }

    function openMenu(showAll = false) {
        isOpen = true;
        menu.hidden = false;
        renderMenu(showAll ? "" : input.value);
    }

    function closeMenu() {
        isOpen = false;
        menu.hidden = true;
        activeIndex = -1;
    }

    function selectOption(opt, notify = true) {
        selectedValue = opt?.value ?? null;
        selectedItem = opt ?? null;
        if (opt && !opt.isEmptyOption) {
            input.value = opt.label;
        } else {
            input.value = "";
        }
        clearBtn.hidden = input.value.length === 0;
        closeMenu();
        if (notify) onChange?.(selectedValue, opt);
    }

    input.addEventListener("focus", () => {
        const showAll = selectedItem !== null && input.value === selectedItem.label;
        openMenu(showAll);
    });

    input.addEventListener("input", () => {
        if (selectedItem && input.value !== selectedItem.label) {
            selectedValue = null;
            selectedItem = null;
            onChange?.(null, null);
        }
        clearBtn.hidden = input.value.length === 0;
        openMenu(false);
    });

    input.addEventListener("keydown", e => {
        if (e.key === "ArrowDown") {
            e.preventDefault();
            if (!isOpen) {
                openMenu(false);
                return;
            }
            if (renderedOptions.length) {
                activeIndex = (activeIndex + 1) % renderedOptions.length;
                updateActiveHighlight();
            }
        } else if (e.key === "ArrowUp") {
            e.preventDefault();
            if (!isOpen) {
                openMenu(false);
                return;
            }
            if (renderedOptions.length) {
                activeIndex = (activeIndex - 1 + renderedOptions.length) % renderedOptions.length;
                updateActiveHighlight();
            }
        } else if (e.key === "Enter") {
            if (isOpen && renderedOptions.length) {
                e.preventDefault();
                const chosen = renderedOptions[activeIndex >= 0 ? activeIndex : 0];
                if (chosen) selectOption(chosen);
            }
        } else if (e.key === "Escape") {
            if (isOpen) {
                e.preventDefault();
                e.stopPropagation();
                closeMenu();
            }
        }
    });

    menu.addEventListener("mousedown", e => {
        const btn = /** @type {HTMLElement|null} */ (/** @type {HTMLElement} */ (e.target).closest(".combo-option"));
        if (!btn) return;
        e.preventDefault();
        const idx = Number(btn.dataset.idx);
        const opt = renderedOptions[idx];
        if (opt) selectOption(opt);
    });

    clearBtn.addEventListener("click", () => {
        selectOption(allowEmpty ? { value: null, label: emptyLabel, isEmptyOption: true } : null, true);
        input.focus();
        openMenu(true);
    });

    /** @param {MouseEvent} e */
    function onDocMouseDown(e) {
        if (!container.isConnected) {
            document.removeEventListener("mousedown", onDocMouseDown);
            return;
        }
        if (!container.contains(/** @type {Node} */ (e.target))) {
            closeMenu();
        }
    }
    document.addEventListener("mousedown", onDocMouseDown);

    return {
        input,
        getValue: () => selectedValue,
        setValue: (val, notify = false) => {
            if (val === null || val === undefined || val === "") {
                selectOption(allowEmpty ? { value: null, label: emptyLabel, isEmptyOption: true } : null, notify);
                return;
            }
            const found = normalizedItems.find(it => it.value === val);
            if (found) selectOption(found, notify);
        },
        clear: (notify = false) => {
            selectOption(null, notify);
        }
    };
}

/* ---------------------------------------------------------------------------
 * TẠO ĐƠN HÀNG MỚI (+ TẠO ĐƠN HÀNG)
 * ------------------------------------------------------------------------- */

async function openCreateOrderModal() {
    let customers = [];
    let variants = [];
    let stores = [];
    let promotions = [];

    try {
        [customers, variants, stores, promotions] = await Promise.all([
            customerApi.getAll(),
            orderApi.getVariants(),
            orderApi.getStores().catch(() => []),
            promotionApi.getAll().catch(() => [])
        ]);
    } catch (err) {
        toast.error(`Không tải được dữ liệu tạo đơn: ${err.message}`);
        return;
    }

    if (!customers.length) {
        toast.warning("Chưa có khách hàng nào trong hệ thống.");
        return;
    }
    if (!variants.length) {
        toast.warning("Chưa có biến thể sản phẩm nào để tạo đơn.");
        return;
    }

    const now = new Date();
    const activePromotions = promotions.filter(p => {
        const start = toDate(p.startDate);
        const end = toDate(p.endDate);
        return start && end && start <= now && end >= now;
    });

    const content = document.createElement("div");
    content.innerHTML = `
        <p class="text-muted mb-4">Tìm kiếm khách hàng theo tên hoặc mã KH, chọn cửa hàng xuất kho và thêm một hoặc nhiều sản phẩm cho đơn hàng.</p>
        <div class="alert alert-danger mb-4" role="alert"></div>
        <div class="form-grid">
            <div class="form-group span-2" data-field="customerId">
                <label class="form-label">Khách hàng <span class="required">*</span></label>
                <div id="coCustomerCombo"></div>
                <div class="form-hint">Tìm theo mã KH (ví dụ: #15, 15), họ tên hoặc email.</div>
                <div class="form-error"></div>
            </div>

            <div class="form-group span-2" data-field="addressId">
                <label class="form-label" for="coAddress">Địa chỉ giao hàng <span class="required">*</span></label>
                <select class="select" id="coAddress" name="addressId" required>
                    <option value="">-- Hãy chọn khách hàng trước --</option>
                </select>
                <div class="form-error"></div>
            </div>

            <div class="form-group span-2" data-field="storeId">
                <label class="form-label">Cửa hàng xuất kho</label>
                <div id="coStoreCombo"></div>
                <div class="form-hint">Để trống để hệ thống tự chọn cửa hàng còn đủ toàn bộ sản phẩm trong đơn.</div>
                <div class="form-error"></div>
            </div>

            <div class="form-group" data-field="paymentMethod">
                <label class="form-label" for="coPaymentMethod">Phương thức thanh toán <span class="required">*</span></label>
                <select class="select" id="coPaymentMethod" name="paymentMethod" required>
                    ${Object.entries(PAYMENT_METHOD_LABELS).map(([value, label]) =>
                        `<option value="${escapeHtml(value)}"${value === "COD" ? " selected" : ""}>${escapeHtml(label)}</option>`
                    ).join("")}
                </select>
                <div class="form-error"></div>
            </div>

            <div class="form-group" data-field="promotionId">
                <label class="form-label" for="coPromotion">Mã khuyến mãi</label>
                <select class="select" id="coPromotion" name="promotionId">
                    <option value="">-- Không áp dụng --</option>
                    ${activePromotions.map(p =>
                        `<option value="${p.id}">${escapeHtml(p.code)} (Giảm ${escapeHtml(formatMoney(p.discountValue))} · HSD: ${escapeHtml(formatDate(p.endDate))})</option>`
                    ).join("")}
                </select>
                <div class="form-error"></div>
            </div>

            <div class="form-group span-2" data-field="items">
                <label class="form-label">Sản phẩm trong đơn <span class="required">*</span></label>
                <div class="order-items-picker">
                    <div class="order-item-adder">
                        <div id="coVariantCombo"></div>
                        <input type="number" class="input" id="coAddQty" min="1" step="1" value="1" aria-label="Số lượng thêm">
                        <button type="button" class="btn btn-secondary" id="coBtnAddItem">+ Thêm SP</button>
                    </div>
                    <div class="form-error mt-2" id="coItemsError"></div>
                    <div class="order-items-list" id="coItemsList"></div>
                    <div class="order-summary-box" id="coSummaryBox"></div>
                </div>
                <div class="form-error"></div>
            </div>
        </div>
    `;

    const footer = document.createElement("div");
    footer.style.display = "contents";
    footer.innerHTML = `
        <button type="button" class="btn btn-secondary" data-close>Hủy</button>
        <button type="submit" class="btn btn-primary" id="coSubmitBtn">Tạo đơn hàng</button>
    `;

    const modal = openModal({
        title: "Tạo đơn hàng mới",
        content,
        footer,
        size: "lg",
        wrapInForm: true
    });

    const form = /** @type {HTMLFormElement} */ (modal.form);
    form.noValidate = true;
    const alertBox = /** @type {HTMLDivElement} */ (content.querySelector(".alert"));
    const addressSelect = /** @type {HTMLSelectElement} */ (content.querySelector("#coAddress"));
    const paymentSelect = /** @type {HTMLSelectElement} */ (content.querySelector("#coPaymentMethod"));
    const promoSelect = /** @type {HTMLSelectElement} */ (content.querySelector("#coPromotion"));
    const addQtyInput = /** @type {HTMLInputElement} */ (content.querySelector("#coAddQty"));
    const addItemBtn = /** @type {HTMLButtonElement} */ (content.querySelector("#coBtnAddItem"));
    const itemsErrorEl = /** @type {HTMLDivElement} */ (content.querySelector("#coItemsError"));
    const itemsListEl = /** @type {HTMLDivElement} */ (content.querySelector("#coItemsList"));
    const summaryBoxEl = /** @type {HTMLDivElement} */ (content.querySelector("#coSummaryBox"));
    const submitBtn = /** @type {HTMLButtonElement} */ (modal.element.querySelector("#coSubmitBtn"));

    /** @type {Array<{ variantId: number, productName: string, color: string, size: string, price: number, quantity: number }>} */
    const selectedItems = [];
    let addrRequestToken = 0;

    function setGroupError(fieldName, message) {
        const group = content.querySelector(`.form-group[data-field="${fieldName}"]`);
        if (!group) return;
        group.querySelector(".input, .select")?.classList.add("is-invalid");
        const box = group.querySelector(":scope > .form-error");
        if (box) box.textContent = message;
    }

    function clearGroupError(fieldName) {
        const group = content.querySelector(`.form-group[data-field="${fieldName}"]`);
        if (!group) return;
        group.querySelectorAll(".is-invalid").forEach(el => el.classList.remove("is-invalid"));
        const box = group.querySelector(":scope > .form-error");
        if (box) box.textContent = "";
    }

    function clearAllModalErrors() {
        alertBox.textContent = "";
        itemsErrorEl.textContent = "";
        content.querySelectorAll(".is-invalid").forEach(el => el.classList.remove("is-invalid"));
        content.querySelectorAll(".form-error").forEach(el => (el.textContent = ""));
    }

    const customerCombo = createSearchableCombo({
        container: /** @type {HTMLElement} */ (content.querySelector("#coCustomerCombo")),
        placeholder: "Nhập mã KH (#15), tên hoặc email khách hàng...",
        items: customers.map(c => ({
            value: c.id,
            label: `#${c.id} – ${c.fullName}`,
            subLabel: c.email || "",
            searchText: `#${c.id} ${c.id} ${c.fullName} ${c.email || ""}`
        })),
        onChange: async cid => {
            clearGroupError("customerId");
            clearGroupError("addressId");
            const token = ++addrRequestToken;

            if (!cid) {
                addressSelect.innerHTML = `<option value="">-- Hãy chọn khách hàng trước --</option>`;
                return;
            }
            addressSelect.innerHTML = `<option value="">Đang tải địa chỉ...</option>`;
            try {
                const list = await addressApi.getByCustomer(cid);
                if (token !== addrRequestToken) return;
                if (!list.length) {
                    addressSelect.innerHTML = `<option value="">-- Khách hàng này chưa có địa chỉ (hãy thêm ở trang Khách hàng) --</option>`;
                    return;
                }
                addressSelect.innerHTML = list
                    .map(a => {
                        const label = [a.street, a.district, a.city, a.country].filter(Boolean).join(", ");
                        return `<option value="${a.id}">${escapeHtml(label)}</option>`;
                    })
                    .join("");
            } catch (err) {
                if (token !== addrRequestToken) return;
                addressSelect.innerHTML = `<option value="">Không tải được địa chỉ</option>`;
                toast.error(err.message);
            }
        }
    });

    const storeCombo = createSearchableCombo({
        container: /** @type {HTMLElement} */ (content.querySelector("#coStoreCombo")),
        placeholder: "Tìm cửa hàng theo mã, tên hoặc địa chỉ (bỏ trống = tự động)...",
        allowEmpty: true,
        emptyLabel: "-- Tự động chọn cửa hàng đủ hàng --",
        items: stores.map(s => ({
            value: s.id,
            label: `#${s.id} – ${s.name}`,
            subLabel: s.location || "",
            searchText: `#${s.id} ${s.id} ${s.name} ${s.location || ""}`
        }))
    });

    const variantItems = variants.map(v => {
        const spec = [v.color, v.size].filter(Boolean).join(" / ");
        return {
            value: v.id,
            label: `#${v.id} – ${v.productName || "Sản phẩm"}${spec ? ` (${spec})` : ""}`,
            subLabel: `Đơn giá: ${formatMoney(v.price)}`,
            searchText: `#${v.id} ${v.id} ${v.productName || ""} ${v.color || ""} ${v.size || ""} ${v.price}`,
            raw: v
        };
    });

    const variantCombo = createSearchableCombo({
        container: /** @type {HTMLElement} */ (content.querySelector("#coVariantCombo")),
        placeholder: "Tìm sản phẩm theo mã, tên, màu hoặc size...",
        items: variantItems,
        onChange: () => { itemsErrorEl.textContent = ""; }
    });

    function renderSummary() {
        const totalQty = selectedItems.reduce((sum, item) => sum + (Number(item.quantity) || 0), 0);
        const subtotal = selectedItems.reduce((sum, item) => sum + item.price * (Number(item.quantity) || 0), 0);
        const promoId = Number(promoSelect.value) || null;
        const promo = promoId ? activePromotions.find(p => p.id === promoId) : null;
        const discount = promo ? Math.min(promo.discountValue, subtotal) : 0;
        const total = subtotal - discount;

        summaryBoxEl.innerHTML = `
            <div class="order-summary-row">
                <span class="text-muted">Số lượng (${formatNumber(selectedItems.length)} dòng · ${formatNumber(totalQty)} sản phẩm)</span>
                <span>Tạm tính: <b>${formatMoney(subtotal)}</b></span>
            </div>
            <div class="order-summary-row">
                <span class="text-muted">Giảm giá ${promo ? `<span class="badge badge-primary">${escapeHtml(promo.code)}</span>` : ""}</span>
                <b class="${discount > 0 ? "text-danger" : "text-muted"}">${discount > 0 ? `-${formatMoney(discount)}` : "0 ₫"}</b>
            </div>
            <div class="order-summary-row order-summary-total">
                <span>Tổng thanh toán dự kiến</span>
                <span>${formatMoney(total)}</span>
            </div>
        `;
    }

    function renderItemsList() {
        if (!selectedItems.length) {
            itemsListEl.innerHTML = `<div class="combo-empty">Chưa có sản phẩm nào. Hãy tìm sản phẩm ở trên và bấm "+ Thêm SP".</div>`;
            renderSummary();
            return;
        }

        itemsListEl.innerHTML = `
            <div class="table-wrapper">
                <table class="table">
                    <thead>
                        <tr>
                            <th>Sản phẩm</th>
                            <th class="col-right">Đơn giá</th>
                            <th class="col-right" style="width:95px">SL</th>
                            <th class="col-right">Thành tiền</th>
                            <th class="table-actions"></th>
                        </tr>
                    </thead>
                    <tbody>
                        ${selectedItems.map((item, idx) => {
                            const spec = [item.color, item.size].filter(Boolean).join(" · ");
                            return `
                                <tr data-idx="${idx}">
                                    <td>
                                        <div class="fw-bold">${escapeHtml(item.productName)}</div>
                                        <div class="text-muted text-sm">#${item.variantId}${spec ? ` · ${escapeHtml(spec)}` : ""}</div>
                                    </td>
                                    <td class="col-right">${formatMoney(item.price)}</td>
                                    <td class="col-right">
                                        <input type="number" class="input order-items-qty" min="1" step="1" value="${item.quantity}" data-idx="${idx}" aria-label="Số lượng">
                                    </td>
                                    <td class="col-right fw-bold" data-line-total="${idx}">${formatMoney(item.price * item.quantity)}</td>
                                    <td class="table-actions">
                                        <button type="button" class="btn btn-ghost btn-danger-text btn-sm" data-remove-idx="${idx}">Xóa</button>
                                    </td>
                                </tr>`;
                        }).join("")}
                    </tbody>
                </table>
            </div>
        `;
        renderSummary();
    }

    addItemBtn.addEventListener("click", () => {
        itemsErrorEl.textContent = "";
        clearGroupError("items");

        const variantId = variantCombo.getValue();
        if (!variantId) {
            itemsErrorEl.textContent = "Vui lòng chọn sản phẩm cần thêm.";
            variantCombo.input.focus();
            return;
        }

        const qty = parseInt(addQtyInput.value, 10);
        if (!Number.isFinite(qty) || qty < 1) {
            itemsErrorEl.textContent = "Số lượng phải lớn hơn hoặc bằng 1.";
            addQtyInput.focus();
            return;
        }

        const found = variantItems.find(v => v.value === variantId)?.raw;
        if (!found) return;

        const existing = selectedItems.find(it => it.variantId === variantId);
        if (existing) {
            existing.quantity += qty;
        } else {
            selectedItems.push({
                variantId: found.id,
                productName: found.productName || `Biến thể #${found.id}`,
                color: found.color || "",
                size: found.size || "",
                price: Number(found.price) || 0,
                quantity: qty
            });
        }

        variantCombo.clear();
        addQtyInput.value = "1";
        variantCombo.input.focus();
        renderItemsList();
    });

    itemsListEl.addEventListener("input", e => {
        const input = /** @type {HTMLInputElement|null} */ (/** @type {HTMLElement} */ (e.target).closest(".order-items-qty"));
        if (!input) return;
        const idx = Number(input.dataset.idx);
        const item = selectedItems[idx];
        if (!item) return;

        const qty = parseInt(input.value, 10);
        if (Number.isFinite(qty) && qty >= 1) {
            item.quantity = qty;
            const totalCell = itemsListEl.querySelector(`[data-line-total="${idx}"]`);
            if (totalCell) totalCell.textContent = formatMoney(item.price * item.quantity);
            renderSummary();
        }
    });

    itemsListEl.addEventListener("change", e => {
        const input = /** @type {HTMLInputElement|null} */ (/** @type {HTMLElement} */ (e.target).closest(".order-items-qty"));
        if (!input) return;
        const idx = Number(input.dataset.idx);
        const item = selectedItems[idx];
        if (!item) return;

        const qty = parseInt(input.value, 10);
        if (!Number.isFinite(qty) || qty < 1) {
            item.quantity = 1;
            input.value = "1";
            const totalCell = itemsListEl.querySelector(`[data-line-total="${idx}"]`);
            if (totalCell) totalCell.textContent = formatMoney(item.price);
            renderSummary();
        }
    });

    itemsListEl.addEventListener("click", e => {
        const btn = /** @type {HTMLButtonElement|null} */ (/** @type {HTMLElement} */ (e.target).closest("[data-remove-idx]"));
        if (!btn) return;
        const idx = Number(btn.dataset.removeIdx);
        if (Number.isInteger(idx) && idx >= 0 && idx < selectedItems.length) {
            selectedItems.splice(idx, 1);
            renderItemsList();
        }
    });

    addressSelect.addEventListener("change", () => clearGroupError("addressId"));
    promoSelect.addEventListener("change", renderSummary);

    renderItemsList();
    customerCombo.input.focus();

    form.addEventListener("submit", async e => {
        e.preventDefault();
        clearAllModalErrors();

        const customerId = customerCombo.getValue();
        const addressId = Number(addressSelect.value) || null;
        const storeId = storeCombo.getValue();
        const promotionId = Number(promoSelect.value) || null;
        const paymentMethod = paymentSelect.value;

        let hasError = false;
        if (!customerId) {
            setGroupError("customerId", "Vui lòng tìm và chọn khách hàng.");
            hasError = true;
        }
        if (!addressId) {
            setGroupError("addressId", "Vui lòng chọn địa chỉ giao hàng.");
            hasError = true;
        }
        if (!selectedItems.length || selectedItems.some(it => !Number.isInteger(it.quantity) || it.quantity < 1)) {
            setGroupError("items", "Đơn hàng phải có ít nhất một sản phẩm với số lượng hợp lệ (>= 1).");
            hasError = true;
        }

        if (hasError) {
            alertBox.textContent = "Vui lòng kiểm tra lại các thông tin bắt buộc.";
            alertBox.scrollIntoView({ block: "nearest" });
            return;
        }

        modal.element.dataset.busy = "1";
        setLoading(submitBtn, true, "Đang tạo...");

        try {
            const created = await orderApi.create({
                customerId,
                addressId,
                promotionId,
                storeId,
                paymentMethod,
                items: selectedItems.map(it => ({ variantId: it.variantId, quantity: it.quantity }))
            });
            delete modal.element.dataset.busy;
            modal.close();
            toast.success(`Đã tạo đơn hàng #${created.id}.`);
            await loadOrders();
        } catch (err) {
            if (err?.errors && typeof err.errors === "object") {
                const leftover = [];
                for (const [key, messages] of Object.entries(err.errors)) {
                    const list = Array.isArray(messages) ? messages : [messages];
                    const group = [...content.querySelectorAll(".form-group[data-field]")]
                        .find(g => g.getAttribute("data-field")?.toLowerCase() === key.toLowerCase());
                    if (group) {
                        setGroupError(group.getAttribute("data-field") || "", list.join(" "));
                    } else {
                        leftover.push(...list);
                    }
                }
                alertBox.textContent = leftover.length ? leftover.join("\n") : (err.message || "Vui lòng kiểm tra lại dữ liệu.");
            } else {
                alertBox.textContent = err?.message ?? "Không thể tạo đơn hàng, vui lòng thử lại.";
            }
            alertBox.scrollIntoView({ block: "nearest" });
        } finally {
            delete modal.element.dataset.busy;
            setLoading(submitBtn, false);
        }
    });
}

/* ---------------------------------------------------------------------------
 * KHỞI ĐỘNG TRANG
 * ------------------------------------------------------------------------- */
if (await initAdminLayout({ title: "Đơn hàng" })) {
    initFilterOptions();
    applyFilters();

    btnAdd.addEventListener("click", openCreateOrderModal);
    btnReload.addEventListener("click", () => loadOrders({ keepPage: true }));

    const onSearch = debounce(text => table.search(text), 300);
    searchInput.addEventListener("input", () => onSearch(searchInput.value));

    statusFilter.addEventListener("change", applyFilters);
    paymentFilter.addEventListener("change", applyFilters);

    await loadOrders();
}
