// Danh sách sản phẩm: lọc, chọn nhiều, xem trước tem và in.
(() => {
    "use strict";
    const $ = (id) => document.getElementById(id);

    // Đổi bộ lọc thì tải lại ngay và về trang đầu (form không gửi số trang).
    const filter = $("productsFilter");
    document.querySelectorAll("[data-auto-submit]").forEach((select) => select.addEventListener("change", () => filter.requestSubmit()));
    // Không đưa các bộ lọc trống lên địa chỉ trang.
    filter?.addEventListener("formdata", (event) => {
        [...event.formData.entries()].forEach(([name, value]) => { if (value === "") event.formData.delete(name); });
    });

    // Đầu đọc mã hoạt động như bàn phím: cần đặt con trỏ vào ô tìm kiếm trước khi quét.
    $("scanButton")?.addEventListener("click", () => {
        const search = $("search");
        search.focus();
        search.select();
        $("scanHint").textContent = "Sẵn sàng: quét bằng đầu đọc mã. Nếu đầu đọc không tự nhấn Enter, hãy nhấn Enter sau khi quét.";
    });

    // Chọn nhiều sản phẩm để in tem
    const boxes = [...document.querySelectorAll("[data-select-product]")];
    const all = $("selectAll");
    const copies = $("bulkCopies");
    const updateSelection = () => {
        const selected = boxes.filter((box) => box.checked);
        if (all) {
            all.checked = boxes.length > 0 && selected.length === boxes.length;
            all.indeterminate = selected.length > 0 && selected.length < boxes.length;
        }
        document.querySelector("[data-selected-count]").textContent = selected.length;
        document.querySelector("[data-selection-help]").hidden = selected.length > 0;
        const badge = document.querySelector("[data-selected-badge]");
        badge.hidden = selected.length === 0;
        badge.textContent = selected.length;
        $("bulkPrintButton").disabled = selected.length === 0;
        $("selectedIds").replaceChildren(...selected.map((box) => {
            const input = document.createElement("input");
            input.type = "hidden";
            input.name = "ids";
            input.value = box.value;
            return input;
        }));
        copies.setCustomValidity(selected.length * Number(copies.value) > 500 ? "Tổng số tem mỗi lần in không được quá 500." : "");
    };
    all?.addEventListener("change", () => { boxes.forEach((box) => { box.checked = all.checked; }); updateSelection(); });
    boxes.forEach((box) => box.addEventListener("change", updateSelection));
    copies.addEventListener("input", updateSelection);
    // Trình duyệt có thể giữ dấu chọn khi quay lại trang.
    window.addEventListener("pageshow", updateSelection);
    updateSelection();

    // Xem trước tem
    const preview = $("labelPreview");
    const triggers = [...document.querySelectorAll("[data-product-preview]")];
    if (!preview || !triggers.length) return;
    const withId = (path, id) => path.replace(/0$/, encodeURIComponent(id));

    const show = (trigger) => {
        const data = trigger.dataset;
        triggers.forEach((item) => item.setAttribute("aria-pressed", String(item === trigger)));
        document.querySelectorAll("[data-preview]").forEach((element) => {
            element.textContent = data[element.dataset.preview] || "";
        });
        preview.querySelector('[data-preview="location"]').hidden = !data.location;

        const hasBarcode = data.hasBarcode === "true";
        $("previewBarcodeBox").hidden = !hasBarcode;
        $("previewNoBarcode").hidden = hasBarcode;
        if (hasBarcode) $("previewBarcode").src = withId(preview.dataset.barcodePath, data.id);
        else $("previewBarcode").removeAttribute("src");
        $("previewQr").src = `${withId(preview.dataset.qrPath, data.id)}?label=true`;
        $("stationId").value = data.id;

        const link = $("previewDetailsLink");
        link.href = withId(link.dataset.detailsPath, data.id);
        const positions = JSON.parse(data.positions);
        $("positionsEmpty").hidden = positions.length > 0;
        $("positionTiles").replaceChildren(...positions.map((position) => {
            const tile = document.createElement("div");
            [["b", position.code], ["span", position.warehouse], ["span", `${position.quantity} ${data.unit}`]].forEach(([tag, text]) => {
                const element = document.createElement(tag);
                element.textContent = text;
                tile.append(element);
            });
            return tile;
        }));
    };
    triggers[0].setAttribute("aria-pressed", "true");
    triggers.forEach((trigger) => trigger.addEventListener("click", () => show(trigger)));
    document.querySelectorAll("[data-print-product]").forEach((button) => button.addEventListener("click", () => {
        show(triggers.find((trigger) => trigger.dataset.id === button.dataset.printProduct));
        const station = $("labelStation");
        station.scrollIntoView({ behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "nearest" });
        station.focus({ preventScroll: true });
    }));

    document.querySelectorAll("[data-copies]").forEach((button) => button.addEventListener("click", () => {
        const input = $("labelCopies");
        input.value = Math.min(50, Math.max(1, (Number.parseInt(input.value, 10) || 1) + Number(button.dataset.copies)));
    }));
})();
