(() => {
    "use strict";
    document.getElementById("print-document")?.addEventListener("click", () => window.print());
    const form = document.getElementById("transfer-form");
    if (!form) return;
    const body = document.getElementById("transfer-lines");
    const template = document.getElementById("transfer-line-template");
    const add = document.getElementById("add-transfer-line");
    const quantity = (text) => {
        if (window.qlkAmbiguousNumber(text)) return null;
        const value = text.trim().replace(",", ".");
        if (!/^\d+(?:\.\d+)?$/.test(value)) return null;
        const [integer, fraction = ""] = value.split(".");
        if (fraction.length > 3 || integer.length > 12) return null;
        return BigInt(integer + fraction.padEnd(3, "0"));
    };
    const warehouse = (side) => form.querySelector(`[name="${side === "from" ? "FromWarehouseId" : "ToWarehouseId"}"]`)?.value ?? "";
    const update = () => {
        body.querySelectorAll("[data-transfer-line]").forEach((row, index) => {
            row.querySelectorAll("[data-field]").forEach((field) => {
                const key = field.dataset.field;
                field.name = `Lines[${index}].${key}`;
                field.id = `Lines_${index}__${key}`;
                const label = field.closest("td").querySelector("label");
                if (label) label.htmlFor = field.id;
            });
            row.querySelectorAll("[data-side]").forEach((select) => {
                const selected = warehouse(select.dataset.side);
                [...select.options].forEach((option) => { option.hidden = option.value !== "" && option.dataset.warehouse !== selected; });
                // Giữ lựa chọn cũ để người dùng thấy lỗi; server cũng kiểm tra kho/vị trí.
                select.setCustomValidity(select.value && select.selectedOptions[0]?.dataset.warehouse !== selected
                    ? `Chọn vị trí thuộc kho ${select.dataset.side === "from" ? "đi" : "đến"}.` : "");
            });
            const from = row.querySelector('[data-field="FromLocationId"]');
            const to = row.querySelector('[data-field="ToLocationId"]');
            if (!to.validationMessage) to.setCustomValidity(from.value && from.value === to.value ? "Vị trí đến phải khác vị trí đi." : "");
            const amount = row.querySelector('[data-field="Quantity"]');
            const value = quantity(amount.value);
            amount.setCustomValidity(window.qlkAmbiguousNumber(amount.value)
                ?? (value !== null && value > 0n ? "" : "Nhập số dương, tối đa 3 chữ số thập phân, số lẻ dùng dấu phẩy (2,5), không dùng dấu ngăn hàng nghìn."));
            row.querySelector("[data-remove-line]").setAttribute("aria-label", `Xóa dòng ${index + 1}`);
        });
        add.disabled = body.children.length >= 100;
    };
    add.addEventListener("click", () => { if (body.children.length < 100) { body.append(template.content.cloneNode(true)); update(); body.lastElementChild.querySelector("select").focus(); } });
    body.addEventListener("click", (event) => { const button = event.target.closest("[data-remove-line]"); if (button) { button.closest("tr").remove(); update(); add.focus(); } });
    form.addEventListener("input", update);
    form.addEventListener("change", update);
    form.addEventListener("submit", (event) => { update(); if (!body.children.length) { event.preventDefault(); window.alert("Phiếu cần ít nhất một dòng hàng."); } else if (!form.reportValidity()) event.preventDefault(); });
    update();
})();
