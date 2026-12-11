/**
 * QuanLyKhoKCN - Enterprise WMS Core JavaScript
 * Handles SQL Server Status, Sidebar Toggle, Modals & Existing Validations
 */
(() => {
    "use strict";

    // Số kiểu "1.500" (dấu chấm, đúng 3 chữ số sau) không rõ là 1500 hay 1,5: trả về thông báo, giống máy chủ
    // (DecimalInputBinder) và nhập Excel. Các trang khác (phiếu, kiểm kê, quét mã) cũng dùng hàm này.
    window.qlkAmbiguousNumber = (text) => {
        const value = String(text ?? "").trim();
        const match = /^(\d+)\.(\d{3})$/.exec(value);
        if (!match) return null;
        const fraction = match[2].replace(/0+$/, "");
        const plain = (match[1] + match[2]).replace(/^0+/, "") || "0";
        return `Không rõ “${value}” là ${plain} hay ${fraction ? `${match[1]},${fraction}` : match[1]}. Gõ số liền không có dấu chấm ngăn hàng nghìn, số lẻ dùng dấu phẩy.`;
    };

    // 1. Existing Decimal Input Formatter & Validator
    document.querySelectorAll("input.decimal-input").forEach((input) => {
        const validate = () => {
            const value = input.value.trim();
            const parts = value.split(/[.,]/);
            const scale = Number(input.dataset.scale || 4);
            const emptyAllowed = value === "" && input.dataset.optional === "true";
            const valid = emptyAllowed || (/^\d+(?:[.,]\d+)?$/.test(value) && (parts.length < 2 || parts[1].length <= scale));
            input.setCustomValidity(window.qlkAmbiguousNumber(value)
                ?? (valid ? "" : `Nhập số không âm, tối đa ${scale} chữ số thập phân, số lẻ dùng dấu phẩy (2,5), không dùng dấu ngăn hàng nghìn.`));
        };
        input.addEventListener("input", validate);
        validate();
    });

    // 2. Existing Password Visibility Toggle
    document.querySelectorAll("[data-password-toggle]").forEach((button) => {
        button.addEventListener("click", () => {
            const input = document.getElementById(button.dataset.passwordToggle);
            if (!input) return;
            const reveal = input.type === "password";
            input.type = reveal ? "text" : "password";
            // Nút có biểu tượng (trang đăng nhập) chỉ đổi chữ và biểu tượng; nút chữ thường đổi cả nội dung.
            const label = button.querySelector("[data-password-toggle-text]");
            const icon = button.querySelector("[data-password-toggle-icon]");
            if (label) label.textContent = reveal ? "Ẩn" : "Hiện";
            else button.textContent = reveal ? "Ẩn" : "Hiện";
            if (icon) icon.textContent = reveal ? "visibility_off" : "visibility";
            button.setAttribute("aria-pressed", String(reveal));
            button.setAttribute("aria-label", reveal ? "Ẩn mật khẩu" : "Hiện mật khẩu");
        });
    });

    // Nút mở/đóng một đoạn ghi chú (ví dụ "Quên mật khẩu?" ở trang đăng nhập).
    document.querySelectorAll("[data-disclosure]").forEach((button) => {
        const panel = document.getElementById(button.dataset.disclosure);
        if (!panel) return;
        button.addEventListener("click", () => {
            const open = panel.hidden;
            panel.hidden = !open;
            button.setAttribute("aria-expanded", String(open));
        });
    });

    // Form có data-submit-loading: khi gửi hợp lệ, nút gửi chuyển sang "đang xử lý" và chặn bấm lần hai.
    document.querySelectorAll("form[data-submit-loading]").forEach((form) => {
        const button = form.querySelector("button[type=submit]");
        const label = button?.querySelector("[data-submit-label]");
        if (!button || !label) return;
        const idleText = label.textContent;
        const reset = () => {
            form.dataset.submitting = "";
            button.classList.remove("is-loading");
            button.removeAttribute("aria-busy");
            label.textContent = idleText;
        };
        form.addEventListener("submit", (event) => {
            if (form.dataset.submitting === "true") { event.preventDefault(); return; }
            if (!form.checkValidity()) return;
            if (window.jQuery && window.jQuery.validator && !window.jQuery(form).valid()) return;
            form.dataset.submitting = "true";
            button.classList.add("is-loading");
            button.setAttribute("aria-busy", "true");
            label.textContent = button.dataset.loadingText || idleText;
        });
        // Quay lại trang bằng nút Back (trình duyệt giữ trang trong bộ nhớ đệm): bỏ trạng thái đang xử lý.
        window.addEventListener("pageshow", (event) => { if (event.persisted) reset(); });
    });

    // 3. Existing Confirmation Dialog on Forms
    document.querySelectorAll("form[data-confirm]").forEach((form) => {
        form.addEventListener("submit", (event) => {
            if (!form.checkValidity()) return;
            if (window.jQuery && window.jQuery.validator && !window.jQuery(form).valid()) return;
            if (!window.confirm(form.dataset.confirm)) event.preventDefault();
        });
    });

    // 4. Focus Validation Summary if present
    const summary = document.querySelector(".validation-summary-errors");
    if (summary) {
        summary.setAttribute("tabindex", "-1");
        summary.focus();
    }

    // 5. Real-time SQL Server Connection Status Checker
    const checkSqlServerStatus = async () => {
        const dot = document.getElementById("sqlStatusDot");
        const text = document.getElementById("sqlStatusText");
        const wrapper = document.getElementById("sqlStatusWrapper");
        if (!dot || !text) return;

        try {
            const response = await fetch(wrapper?.dataset.statusUrl || "/Home/CheckDatabaseStatus", {
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            if (!response.ok) throw new Error("HTTP error " + response.status);

            const data = await response.json();
            if (data && data.isConnected) {
                dot.className = "sql-status-dot online";
                text.textContent = "Trực tuyến";
                if (wrapper) wrapper.setAttribute("title", "SQL Server đang kết nối tốt");
            } else {
                dot.className = "sql-status-dot offline";
                text.textContent = "Mất kết nối";
                if (wrapper) wrapper.setAttribute("title", "Không thể kết nối SQL Server");
            }
        } catch {
            dot.className = "sql-status-dot offline";
            text.textContent = "Ngoại tuyến";
            if (wrapper) wrapper.setAttribute("title", "Không thể kiểm tra kết nối SQL Server");
        }
    };

    // Run status check on page load and periodically every 60 seconds
    checkSqlServerStatus();
    setInterval(checkSqlServerStatus, 60000);

    // 6. Thanh trên cùng: luôn ghim ở đầu trang, chỉ đổ bóng khi trang đã cuộn xuống.
    //    Nút "Lên đầu trang" (motion.css): hiện khi đã cuộn xuống hơn khoảng một màn hình.
    const header = document.getElementById("enterpriseHeader");
    const backToTop = document.getElementById("backToTopBtn");
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
    if (header || backToTop) {
        let scrollPending = false;
        const updateOnScroll = () => {
            scrollPending = false;
            header?.classList.toggle("is-scrolled", window.scrollY > 4);
            backToTop?.classList.toggle("is-visible", window.scrollY > Math.max(600, window.innerHeight));
        };
        window.addEventListener("scroll", () => {
            if (scrollPending) return;
            scrollPending = true;
            window.requestAnimationFrame(updateOnScroll);
        }, { passive: true });
        updateOnScroll();
    }
    if (backToTop) {
        backToTop.addEventListener("click", () => {
            window.scrollTo({ top: 0, behavior: reducedMotion.matches ? "auto" : "smooth" });
            // Nút sẽ ẩn đi: chuyển tiêu điểm bàn phím về đầu nội dung để không bị mất chỗ.
            document.getElementById("main-content")?.focus({ preventScroll: true });
        });
    }

    // 6b. Trang đăng nhập: parallax hình kệ hàng theo chuột (chỉ máy có chuột, motion.css đọc --px, --py).
    const loginBrand = document.querySelector(".login-brand");
    const loginArt = loginBrand?.querySelector(".login-art");
    const finePointer = window.matchMedia("(hover: hover) and (pointer: fine)");
    if (loginBrand && loginArt) {
        let artFrame = 0;
        let pointerX = 0;
        let pointerY = 0;
        const applyArt = () => {
            artFrame = 0;
            loginArt.style.setProperty("--px", pointerX.toFixed(3));
            loginArt.style.setProperty("--py", pointerY.toFixed(3));
        };
        const queueArt = () => { if (!artFrame) artFrame = window.requestAnimationFrame(applyArt); };
        loginBrand.addEventListener("pointermove", (event) => {
            if (!finePointer.matches || reducedMotion.matches) return;
            const box = loginBrand.getBoundingClientRect();
            pointerX = Math.max(-1, Math.min(1, ((event.clientX - box.left) / box.width) * 2 - 1));
            pointerY = Math.max(-1, Math.min(1, ((event.clientY - box.top) / box.height) * 2 - 1));
            queueArt();
        }, { passive: true });
        loginBrand.addEventListener("pointerleave", () => {
            pointerX = 0;
            pointerY = 0;
            queueArt();
        });
    }

    // 7. Menu trên điện thoại/máy tính bảng (dưới 992px): nút menu mở ngăn kéo qua Bootstrap (data-bs-toggle).
    // Ở đây chỉ báo trạng thái mở/đóng cho trình đọc màn hình và đóng ngăn kéo khi màn hình rộng ra cỡ máy tính
    // (xoay máy tính bảng), để lớp phủ tối không còn che trang.
    const sidebarToggleBtn = document.getElementById("sidebarToggleBtn");
    const sidebarElement = document.getElementById("appSidebar");

    if (sidebarToggleBtn && sidebarElement) {
        sidebarElement.addEventListener("show.bs.offcanvas", () => sidebarToggleBtn.setAttribute("aria-expanded", "true"));
        sidebarElement.addEventListener("hidden.bs.offcanvas", () => sidebarToggleBtn.setAttribute("aria-expanded", "false"));
        window.matchMedia("(min-width: 992px)").addEventListener("change", (event) => {
            if (event.matches) window.bootstrap?.Offcanvas?.getInstance(sidebarElement)?.hide();
        });
    }

    // 8. Menu trên máy tính: nút thu gọn thành cột biểu tượng. Lựa chọn lưu trong cookie để máy chủ
    // đặt sẵn lớp sidebar-collapsed ở lần mở trang sau (trang không bị giật khi tải).
    const collapseBtn = document.getElementById("sidebarCollapseBtn");
    if (collapseBtn) {
        collapseBtn.addEventListener("click", () => {
            const collapsed = !document.body.classList.contains("sidebar-collapsed");
            document.body.classList.toggle("sidebar-collapsed", collapsed);
            const label = collapsed ? "Mở rộng menu" : "Thu gọn menu";
            collapseBtn.setAttribute("aria-expanded", String(!collapsed));
            collapseBtn.setAttribute("aria-label", label);
            collapseBtn.title = label;
            document.cookie = `qlk_sidebar=${collapsed ? "collapsed" : "expanded"}; path=/; max-age=31536000; samesite=lax${location.protocol === "https:" ? "; secure" : ""}`;
        });
    }

    // 9. Mục có mục con (Tồn kho, Báo cáo & Thống kê): nút mũi tên mở/thu danh sách mục con.
    document.querySelectorAll(".nav-expand").forEach((button) => {
        button.addEventListener("click", () => {
            const open = button.getAttribute("aria-expanded") !== "true";
            button.setAttribute("aria-expanded", String(open));
            const list = document.getElementById(button.getAttribute("aria-controls"));
            if (list) list.hidden = !open;
        });
    });

    // 10. Ô "Tìm kiếm chức năng...": lọc mục menu theo chữ gõ, không phân biệt dấu (gõ "ton kho" vẫn ra "Tồn kho").
    // Mục con khớp thì mục cha hiện kèm và danh sách mục con mở ra. Enter mở mục khớp đầu tiên, Esc xóa ô.
    const menuFilter = document.getElementById("sidebarFilter");
    if (menuFilter) {
        const fold = (text) => text.normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/đ/gi, "d").toLowerCase().replace(/\s+/g, " ").trim();
        const entries = [...document.querySelectorAll("[data-nav-entry]")];
        const sections = [...document.querySelectorAll("[data-nav-section]")];
        const emptyNote = document.getElementById("sidebarFilterEmpty");
        let firstMatch = null;
        const applyFilter = () => {
            const query = fold(menuFilter.value);
            firstMatch = null;
            entries.forEach((entry) => {
                const link = entry.querySelector(".nav-item-link");
                const ownMatch = !query || fold(link.textContent).includes(query);
                let childMatch = false;
                entry.querySelectorAll(".nav-children > li").forEach((child) => {
                    const match = query !== "" && fold(child.textContent).includes(query);
                    if (match && !ownMatch && !childMatch) firstMatch ??= child.querySelector("a");
                    childMatch ||= match;
                    child.hidden = query !== "" && !ownMatch && !match;
                });
                if (query && ownMatch) firstMatch ??= link;
                entry.hidden = !(ownMatch || childMatch);
                const button = entry.querySelector(".nav-expand");
                const list = entry.querySelector(".nav-children");
                if (list && button) list.hidden = !(childMatch || button.getAttribute("aria-expanded") === "true");
            });
            sections.forEach((section) => { section.hidden = !section.querySelector("[data-nav-entry]:not([hidden])"); });
            const none = query !== "" && entries.every((entry) => entry.hidden);
            if (emptyNote) {
                emptyNote.hidden = !none;
                emptyNote.textContent = none ? `Không có chức năng nào khớp “${menuFilter.value.trim()}”.` : "";
            }
        };
        menuFilter.addEventListener("input", applyFilter);
        menuFilter.addEventListener("keydown", (event) => {
            if (event.key === "Enter" && firstMatch) {
                event.preventDefault();
                window.location.assign(firstMatch.href);
            } else if (event.key === "Escape" && menuFilter.value) {
                event.preventDefault();
                event.stopPropagation(); // Esc đầu tiên chỉ xóa ô, không đóng ngăn kéo menu trên điện thoại.
                menuFilter.value = "";
                applyFilter();
            }
        });
    }

    // 11. Future Roadmap Feature Modal Dynamic Content
    const futureModal = document.getElementById("futureFeatureModal");
    if (futureModal) {
        futureModal.addEventListener("show.bs.modal", (event) => {
            const trigger = event.relatedTarget;
            if (!trigger) return;
            const featureName = trigger.dataset.featureName || "Tính năng phân hệ";
            const titleEl = document.getElementById("featureModalTitle");
            const headlineEl = document.getElementById("featureModalHeadline");
            const descEl = document.getElementById("featureModalDescription");

            if (titleEl) titleEl.textContent = featureName;
            if (headlineEl) headlineEl.textContent = `Phân hệ ${featureName} đang hoàn thiện`;
            if (descEl) descEl.textContent = `Chức năng "${featureName}" được thiết kế theo đúng chuẩn Enterprise WMS và đang nằm trong kế hoạch triển khai của giai đoạn kế tiếp theo tài liệu kỹ thuật.`;
        });
    }
})();
