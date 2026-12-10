(() => {
    "use strict";

    // Form tạo phiếu: chỉ hiện vị trí của kho đã chọn và bỏ chọn vị trí của kho khác.
    const create = document.getElementById("count-create-form");
    if (create) {
        const warehouse = create.querySelector('[name="WarehouseId"]');
        const filter = () => create.querySelectorAll("[data-warehouse]").forEach((label) => {
            label.hidden = label.dataset.warehouse !== warehouse.value;
            if (label.hidden) label.querySelector("input").checked = false;
        });
        warehouse.addEventListener("change", filter);
        filter();
    }

    // Tính thử chênh lệch bằng số nguyên (đơn vị 0,001); máy chủ luôn tính lại.
    const units = (text) => {
        const match = /^(\d{1,15})(?:[.,](\d{1,3}))?$/.exec(text.trim());
        return match ? BigInt(match[1] + (match[2] ?? "").padEnd(3, "0")) : null;
    };
    // Số người dùng gõ: kiểu "1.500" coi như không hợp lệ (xem site.js).
    const typed = (text) => (window.qlkAmbiguousNumber(text) ? null : units(text));
    const format = (value) => {
        const digits = (value < 0n ? -value : value).toString().padStart(4, "0");
        const fraction = digits.slice(-3).replace(/0+$/, "");
        const sign = value > 0n ? "+" : value < 0n ? "-" : "";
        return sign + digits.slice(0, -3).replace(/\B(?=(\d{3})+(?!\d))/g, ".") + (fraction ? "," + fraction : "");
    };
    document.querySelectorAll(".count-input").forEach((input) => {
        const cell = input.closest("tr").querySelector("[data-difference]");
        const update = () => {
            const counted = typed(input.value);
            const difference = counted === null ? null : counted - units(input.dataset.book);
            cell.textContent = difference === null ? "—" : format(difference);
            cell.classList.toggle("count-minus", difference !== null && difference < 0n);
            cell.classList.toggle("count-plus", difference !== null && difference > 0n);
        };
        input.addEventListener("input", update);
        update();
    });

    // Một form có nhiều nút nên hỏi xác nhận theo từng nút.
    document.querySelectorAll("[data-confirm-click]").forEach((button) => {
        button.addEventListener("click", (event) => {
            if (button.form.checkValidity() && !window.confirm(button.dataset.confirmClick)) event.preventDefault();
        });
    });
})();
