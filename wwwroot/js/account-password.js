/**
 * Trang Đổi mật khẩu: đo độ mạnh mật khẩu mới ngay khi gõ và đánh dấu điều kiện đã đạt.
 * Cùng quy tắc với máy chủ (IdentityServiceCollectionExtensions): từ 12 ký tự, có chữ hoa, chữ thường,
 * chữ số, ký tự đặc biệt. Chỉ hiển thị, không chặn gửi: máy chủ vẫn kiểm tra lại.
 * Nút Hiện/Ẩn của cả ba ô do site.js xử lý (data-password-toggle).
 */
(() => {
    "use strict";

    const input = document.getElementById("NewPassword");
    const meter = document.getElementById("pw-meter");
    const status = document.getElementById("pw-strength-text");
    if (!input || !meter || !status) return;

    const label = status.querySelector("strong");
    const lengthRule = document.querySelector('[data-rule="length"]');
    const classesRule = document.querySelector('[data-rule="classes"]');
    const names = ["Chưa nhập", "Rất yếu", "Yếu", "Trung bình", "Mạnh", "Rất mạnh"];

    const update = () => {
        const value = input.value;
        const checks = {
            length: value.length >= 12,
            lower: /\p{Ll}/u.test(value),
            upper: /\p{Lu}/u.test(value),
            digit: /\d/.test(value),
            special: /[^\p{L}\p{Nd}]/u.test(value), // như char.IsLetterOrDigit của .NET
        };
        // Mỗi điều kiện đạt sáng thêm một đoạn; đủ cả 5 là đạt yêu cầu của hệ thống ("Rất mạnh").
        const level = value ? Math.max(1, Object.values(checks).filter(Boolean).length) : 0;
        meter.dataset.level = String(level);
        status.dataset.level = String(level);
        if (label) label.textContent = names[level];
        lengthRule?.classList.toggle("is-met", checks.length);
        classesRule?.classList.toggle("is-met", checks.lower && checks.upper && checks.digit && checks.special);
    };

    input.addEventListener("input", update);
    update();
})();
