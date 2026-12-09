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
            button.textContent = reveal ? "Ẩn" : "Hiện";
            button.setAttribute("aria-pressed", String(reveal));
            button.setAttribute("aria-label", reveal ? "Ẩn mật khẩu" : "Hiện mật khẩu");
        });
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
    const header = document.getElementById("enterpriseHeader");
    if (header) {
        let shadowPending = false;
        const updateHeaderShadow = () => {
            shadowPending = false;
            header.classList.toggle("is-scrolled", window.scrollY > 4);
        };
        window.addEventListener("scroll", () => {
            if (shadowPending) return;
            shadowPending = true;
            window.requestAnimationFrame(updateHeaderShadow);
        }, { passive: true });
        updateHeaderShadow();
    }

    // 7. Menu trên điện thoại/máy tính bảng (dưới 992px): nút menu mở ngăn kéo qua Bootstrap (data-bs-toggle).
    // Ở đây chỉ báo trạng thái mở/đóng cho trình đọc màn hình và đóng ngăn kéo khi màn hình rộng ra cỡ máy tính
    // (xoay máy tính bảng), để lớp phủ tối không còn che trang.
    const sidebarToggleBtn = document.getElementById("sidebarToggleBtn");
    const sidebarElement = document.getElementById("appSidebar");
    document.body.classList.remove("sidebar-collapsed");

    if (sidebarToggleBtn && sidebarElement) {
        sidebarElement.addEventListener("show.bs.offcanvas", () => sidebarToggleBtn.setAttribute("aria-expanded", "true"));
        sidebarElement.addEventListener("hidden.bs.offcanvas", () => sidebarToggleBtn.setAttribute("aria-expanded", "false"));
        window.matchMedia("(min-width: 992px)").addEventListener("change", (event) => {
            if (event.matches) window.bootstrap?.Offcanvas?.getInstance(sidebarElement)?.hide();
        });
    }

    // 8. Future Roadmap Feature Modal Dynamic Content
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
