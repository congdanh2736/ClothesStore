/*
 * Điều hướng nội bộ Admin không tải lại tài liệu.
 * Trang HTML được tải khi mở lần đầu, lưu cache, sau đó khởi chạy lại module trang.
 */

const pageCache = new Map();
let navigationId = 0;
let routerStarted = false;

const isAdminPage = url => url.origin === window.location.origin
    && url.pathname.startsWith("/admin/")
    && url.pathname.endsWith(".html")
    && !url.pathname.endsWith("/login.html");

export function startAdminRouter() {
    if (routerStarted) return;
    routerStarted = true;

    document.addEventListener("click", event => {
        const target = event.target instanceof Element ? event.target : null;
        const anchor = target?.closest("a[href]");
        if (!anchor || event.defaultPrevented || event.button !== 0
            || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey
            || anchor.target || anchor.hasAttribute("download")) return;

        const url = new URL(anchor.href, window.location.href);
        if (!isAdminPage(url)) return;

        event.preventDefault();
        void navigateAdmin(url.href);
    });

    window.addEventListener("popstate", () => {
        if (isAdminPage(new URL(window.location.href))) void navigateAdmin(window.location.href, { history: "none" });
        else window.location.reload();
    });
}

export async function navigateAdmin(destination, { history = "push" } = {}) {
    const url = new URL(destination, window.location.href);
    if (!isAdminPage(url)) {
        window.location.assign(url.href);
        return;
    }

    const currentUrl = new URL(window.location.href);
    if (url.href === currentUrl.href && history !== "none") return;

    const requestId = ++navigationId;
    try {
        const html = await getPageHtml(url);
        const nextDocument = new DOMParser().parseFromString(html, "text/html");
        const nextContent = nextDocument.querySelector(".admin-content");
        const scripts = [...nextDocument.querySelectorAll('script[type="module"][src]')];
        if (!nextContent || scripts.length === 0) {
            window.location.assign(url.href);
            return;
        }

        await syncRouteStyles(nextDocument);
        if (requestId !== navigationId) return;

        const currentContent = document.querySelector(".admin-content");
        if (!currentContent) {
            window.location.assign(url.href);
            return;
        }

        currentContent.classList.add("route-leaving");
        document.querySelector("#topbar")?.classList.add("route-changing");
        await wait(100);
        if (requestId !== navigationId) return;

        const content = document.importNode(nextContent, true);
        content.classList.add("route-entering");
        currentContent.replaceWith(content);
        document.body.className = nextDocument.body.className;
        document.title = nextDocument.title || "ClothesStore Admin";

        if (history === "push") window.history.pushState({}, "", url.href);
        window.scrollTo(0, 0);

        for (const script of scripts) {
            const moduleUrl = new URL(script.getAttribute("src"), url);
            moduleUrl.searchParams.set("__spa", String(requestId));
            await import(moduleUrl.href);
        }

        requestAnimationFrame(() => document.querySelector("#topbar")?.classList.remove("route-changing"));
        content.addEventListener("animationend", () => content.classList.remove("route-entering"), { once: true });
    } catch (error) {
        console.error("[admin-router] Không thể chuyển trang:", error);
        if (requestId === navigationId) window.location.assign(url.href);
    }
}

async function getPageHtml(url) {
    const key = url.pathname;
    if (pageCache.has(key)) return pageCache.get(key);

    const response = await fetch(url.href, { headers: { "X-Requested-With": "AdminRouter" } });
    if (!response.ok) throw new Error(`Không tải được trang (${response.status}).`);
    const html = await response.text();
    pageCache.set(key, html);
    return html;
}

async function syncRouteStyles(nextDocument) {
    const keep = new Set();
    const links = [...nextDocument.querySelectorAll('link[rel="stylesheet"]')];

    for (const source of links) {
        const href = new URL(source.getAttribute("href"), window.location.href).href;
        keep.add(href);
        const exists = [...document.head.querySelectorAll('link[rel="stylesheet"]')]
            .some(link => link.href === href);
        if (exists) continue;

        const link = document.createElement("link");
        link.rel = "stylesheet";
        link.href = href;
        link.dataset.adminRouteStyle = "true";
        document.head.appendChild(link);
        await new Promise(resolve => {
            link.addEventListener("load", resolve, { once: true });
            link.addEventListener("error", resolve, { once: true });
        });
    }

    document.head.querySelectorAll('link[data-admin-route-style="true"]').forEach(link => {
        if (!keep.has(link.href)) link.remove();
    });
}

function wait(milliseconds) {
    return new Promise(resolve => window.setTimeout(resolve, milliseconds));
}
