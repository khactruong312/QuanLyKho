(() => {
    "use strict";
    document.getElementById("print-document")?.addEventListener("click", () => window.print());
    const form = document.getElementById("warehouse-document-form");
    if (!form) return;
    const body = document.getElementById("document-lines");
    const template = document.getElementById("document-line-template");
    const add = document.getElementById("add-document-line");
    const receipt = form.dataset.receipt === "true";
    const scaled = (text, scale) => {
        if (window.qlkAmbiguousNumber(text)) return null;
        const value = text.trim().replace(",", ".");
        if (!/^\d+(?:\.\d+)?$/.test(value)) return null;
        const [integer, fraction = ""] = value.split(".");
        if (fraction.length > scale || integer.length > 15) return null;
        return BigInt(integer + fraction.padEnd(scale, "0"));
    };
    const money = (units) => {
        const value = units.toString().padStart(5, "0");
        // Bỏ số 0 thừa sau dấu phẩy: 288.832.500 thay vì 288.832.500,0000.
        const fraction = value.slice(-4).replace(/0+$/, "");
        return value.slice(0, -4).replace(/\B(?=(\d{3})+(?!\d))/g, ".") + (fraction ? "," + fraction : "");
    };
    const update = () => {
        let total = 0n, complete = true;
        body.querySelectorAll("[data-document-line]").forEach((row, index) => {
            row.querySelectorAll("[data-field]").forEach((field) => {
                const key = field.dataset.field;
                field.name = `Lines[${index}].${key}`;
                field.id = `Lines_${index}__${key}`;
                const label = field.closest("td").querySelector("label");
                if (label) label.htmlFor = field.id;
                if (field.dataset.scale) {
                    const value = scaled(field.value, Number(field.dataset.scale));
                    const valid = value !== null && (key !== "Quantity" || value > 0n);
                    field.setCustomValidity(window.qlkAmbiguousNumber(field.value)
                        ?? (valid ? "" : `Nhập ${key === "Quantity" ? "số dương" : "số không âm"}, tối đa ${field.dataset.scale} chữ số thập phân, số lẻ dùng dấu phẩy (2,5), không dùng dấu ngăn hàng nghìn.`));
                }
            });
            // Form yêu cầu cấp phát không có cột vị trí.
            const location = row.querySelector('[data-field="LocationId"]');
            if (location) {
                const warehouse = form.querySelector('[name="WarehouseId"]').value;
                [...location.options].forEach((option) => { option.hidden = option.value !== "" && option.dataset.warehouse !== warehouse; });
                // Giữ lựa chọn cũ để người dùng thấy lỗi; server cũng kiểm tra kho/vị trí.
                location.setCustomValidity(location.value && location.selectedOptions[0]?.dataset.warehouse !== warehouse ? "Chọn vị trí thuộc kho đã chọn." : "");
            }
            const remove = row.querySelector("[data-remove-line]");
            remove.setAttribute("aria-label", `Xóa dòng ${index + 1}`);
            if (receipt) {
                const qty = scaled(row.querySelector('[data-field="Quantity"]').value, 3);
                const price = scaled(row.querySelector('[data-field="Price"]').value, 4);
                const valid = qty !== null && price !== null;
                const value = valid ? (qty * price + 500n) / 1000n : 0n;
                row.querySelector("[data-line-total]").textContent = valid ? money(value) : "—";
                total += value; complete &&= valid;
            }
        });
        if (receipt) document.getElementById("document-total").textContent = complete ? money(total) : "Kiểm tra dữ liệu";
        add.disabled = body.children.length >= 100;
    };
    add.addEventListener("click", () => { if (body.children.length < 100) { body.append(template.content.cloneNode(true)); update(); body.lastElementChild.querySelector("select").focus(); } });
    body.addEventListener("click", (event) => { const button = event.target.closest("[data-remove-line]"); if (button) { button.closest("tr").remove(); update(); add.focus(); } });
    form.addEventListener("input", update);
    form.addEventListener("change", update);
    form.addEventListener("submit", (event) => { update(); if (!body.children.length) { event.preventDefault(); window.alert("Phiếu cần ít nhất một dòng hàng."); } else if (!form.reportValidity()) event.preventDefault(); });
    update();
})();
