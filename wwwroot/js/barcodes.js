// Trang 8. In & Quét Barcode/QR.
(() => {
    // Quét mã: đầu đọc mã gõ như bàn phím rồi nhấn Enter. Nếu ô quét mất focus (vừa bấm nút/liên kết khác),
    // ký tự đầu tiên đưa focus về ô quét, để Enter gửi mã chứ không bấm lại nút/liên kết đó.
    const scan = document.querySelector("[data-scan-input]");
    const typing = (target) => target instanceof Element && target.closest('textarea, select, [contenteditable=""], [contenteditable="true"], '
        + 'input:not([type="checkbox"]):not([type="radio"]):not([type="button"]):not([type="submit"]):not([type="reset"])');
    if (scan) {
        document.addEventListener("keydown", (event) => {
            if (event.ctrlKey || event.altKey || event.metaKey || event.key.length !== 1 || event.key === " ") return;
            if (typing(event.target)) return;
            scan.focus();
        });
    }

    // In tem hàng loạt: đếm sản phẩm/tem đã chọn, chặn quá 500 tem như trang in.
    const form = document.getElementById("label-print");
    const boxes = form ? [...form.querySelectorAll('input[name="ids"]')] : [];
    if (!form || boxes.length === 0) return;
    const all = form.querySelector("[data-label-all]");
    const copies = form.querySelector("[data-label-copies]");
    const selected = form.querySelector("[data-label-selected]");
    const total = form.querySelector("[data-label-total]");
    const warning = form.querySelector("[data-label-warning]");
    const submit = form.querySelector("[data-label-submit]");
    const max = Number(form.dataset.labelMax);
    const update = () => {
        const count = boxes.filter((box) => box.checked).length;
        const perProduct = Number(copies.value);
        const valid = Number.isInteger(perProduct) && perProduct >= 1 && perProduct <= 50;
        const labels = valid ? count * perProduct : 0;
        selected.textContent = count.toLocaleString("vi-VN");
        total.textContent = labels.toLocaleString("vi-VN");
        all.checked = count === boxes.length;
        all.indeterminate = count > 0 && count < boxes.length;
        warning.hidden = labels <= max;
        submit.disabled = count === 0 || !valid || labels > max;
    };
    all.addEventListener("change", () => { boxes.forEach((box) => { box.checked = all.checked; }); update(); });
    boxes.forEach((box) => box.addEventListener("change", update));
    copies.addEventListener("input", update);
    update();
})();
