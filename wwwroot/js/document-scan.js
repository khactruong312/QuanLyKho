(() => {
    "use strict";
    const box = document.getElementById("document-scan-box");
    const form = document.getElementById("warehouse-document-form");
    if (!box || !form) return;
    const input = document.getElementById("document-scan");
    const log = document.getElementById("document-scan-log");
    const body = document.getElementById("document-lines");
    const template = document.getElementById("document-line-template");
    const save = form.querySelector('.form-actions [type="submit"]');
    const receipt = form.dataset.receipt === "true";
    const linked = box.dataset.linked === "true";
    const field = (row, name) => row.querySelector(`[data-field="${name}"]`);
    // warehouse-documents.js nghe sự kiện này để đánh lại tên ô, kiểm tra và tính tổng.
    const refresh = () => form.dispatchEvent(new Event("input"));

    const report = (text, ok) => {
        const item = document.createElement("li");
        item.className = ok ? "scan-ok" : "scan-error";
        item.textContent = `${ok ? "✓" : "✕"} ${text}`;
        log.prepend(item);
        while (log.children.length > 8) log.lastElementChild.remove();
    };
    const highlight = (rows) => {
        body.querySelectorAll(".scan-highlight").forEach((row) => row.classList.remove("scan-highlight"));
        rows.forEach((row) => row.classList.add("scan-highlight"));
        rows[0]?.scrollIntoView({ block: "nearest" });
    };

    // Số lượng tính bằng số nguyên (đơn vị 0,001) để không sai số thập phân.
    const units = (text) => {
        const match = /^(\d{1,15})(?:[.,](\d{1,3}))?$/.exec(text.trim());
        return match ? BigInt(match[1] + (match[2] ?? "").padEnd(3, "0")) : null;
    };
    // Số người dùng gõ: kiểu "1.500" coi như không hợp lệ (xem site.js).
    const typed = (text) => (window.qlkAmbiguousNumber(text) ? null : units(text));
    const display = (value) => {
        const digits = value.toString().padStart(4, "0");
        const fraction = digits.slice(-3).replace(/0+$/, "");
        return digits.slice(0, -3) + (fraction ? "," + fraction : "");
    };
    const one = 1000n;

    // Trả về thông báo lỗi nếu quét thêm 1 sẽ vượt số còn được cấp của yêu cầu.
    const requestError = (id, rows, name) => {
        if (!linked) return null;
        const request = document.querySelector(`[data-request-product="${id}"]`);
        if (!request) return `${name} không có trong danh sách được duyệt.`;
        const remaining = units(request.dataset.remaining) ?? 0n;
        const total = rows.reduce((sum, row) => sum + (typed(field(row, "Quantity").value) ?? 0n), 0n);
        return total + one > remaining
            ? `${name}: phiếu đang có ${display(total)}, chỉ được cấp ${display(remaining)} nên không cộng thêm.` : null;
    };

    const apply = ({ productId, name }) => {
        const id = String(productId);
        const rows = [...body.querySelectorAll("[data-document-line]")];
        const matches = rows.filter((row) => field(row, "ProductId").value === id);
        const blocked = requestError(id, matches, name);
        if (blocked) { highlight(matches); return report(blocked, false); }
        if (matches.length > 1) {
            highlight(matches);
            return report(`${name} đang có ${matches.length} dòng. Hãy sửa số lượng ở đúng dòng.`, false);
        }
        if (matches.length === 1) {
            const quantity = field(matches[0], "Quantity");
            const current = typed(quantity.value);
            highlight(matches);
            if (current === null || (current + one).toString().length > 18) return report(`${name}: số lượng hiện tại không hợp lệ hoặc quá lớn. Hãy sửa rồi quét lại.`, false);
            quantity.value = display(current + one);
            refresh();
            return report(`${name}: số lượng ${quantity.value}`, true);
        }
        if (![...template.content.querySelector('[data-field="ProductId"]').options].some((option) => option.value === id))
            return report(`${name} chưa có trong danh sách của trang này. Hãy lưu phiếu nếu cần rồi tải lại trang.`, false);

        // Dùng dòng trống ban đầu nếu người dùng chưa nhập gì vào đó.
        let row = rows.find((item) => !field(item, "ProductId").value && !field(item, "LocationId").value
            && ["", "0", "1"].includes(field(item, "Quantity").value.trim()) && (!receipt || ["", "0"].includes(field(item, "Price").value.trim())));
        if (!row) {
            if (rows.length >= 100) return report(`Phiếu đã đủ 100 dòng, chưa thêm ${name}.`, false);
            body.append(template.content.cloneNode(true));
            row = body.lastElementChild;
        }
        field(row, "ProductId").value = id;
        field(row, "Quantity").value = "1";
        // Để trống để bắt buộc nhập, tránh vô tình nhập kho với giá 0 đ.
        if (receipt) field(row, "Price").value = "";
        refresh();
        highlight([row]);
        report(`${name}: đã thêm dòng mới. Hãy chọn vị trí${receipt ? " và nhập đơn giá" : ""}.`, true);
    };

    const lookup = async (code) => {
        let result;
        try {
            const response = await fetch(`${box.dataset.scanUrl}?${new URLSearchParams({ code })}`,
                { headers: { Accept: "application/json" }, cache: "no-store", signal: AbortSignal.timeout(10000) });
            // Hết phiên đăng nhập thì máy chủ chuyển sang trang HTML.
            if (!response.ok || response.redirected || !response.headers.get("content-type")?.includes("application/json")) throw new Error("scan");
            result = await response.json();
        } catch {
            return report(`Chưa xử lý được mã “${code}” do mất kết nối hoặc hết phiên đăng nhập. Phiếu không thay đổi; hãy kiểm tra rồi quét lại.`, false);
        }
        if (result.ok) apply(result); else report(result.message, false);
    };

    // Xử lý lần lượt theo thứ tự quét; chưa cho lưu khi còn mã đang xử lý.
    let queue = Promise.resolve(), pending = 0;
    const enqueue = (text) => {
        const code = text.trim();
        if (!code) return;
        pending++;
        save.disabled = true;
        queue = queue.then(() => lookup(code))
            .catch(() => report(`Có lỗi khi xử lý mã “${code}”. Hãy kiểm tra các dòng trong phiếu.`, false))
            .finally(() => { if (--pending === 0) save.disabled = false; });
    };
    form.addEventListener("submit", (event) => {
        if (pending === 0) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        report("Đang xử lý mã vừa quét. Hãy đợi rồi bấm Lưu lại.", false);
    }, true);

    // Máy quét gõ rất nhanh rồi nhấn Enter. Nếu con trỏ đang ở ô khác (ví dụ Số lượng),
    // trả ô đó về giá trị trước khi quét và xử lý như một lần quét.
    const maxGap = 50, minLength = 4;
    let burst = null;
    document.addEventListener("keydown", (event) => {
        const target = event.target;
        if (!(target === document.body || form.contains(target))) { burst = null; return; }
        if (event.isComposing || event.ctrlKey || event.altKey || event.metaKey) { burst = null; return; }
        if (event.key === "Shift") return; // Máy quét giữ Shift khi gõ chữ hoa.
        if (event.key === "Enter") {
            const scanned = burst && burst.target === target && burst.text.length >= minLength && event.timeStamp - burst.last <= maxGap ? burst : null;
            burst = null;
            if (target === input) {
                event.preventDefault();
                enqueue(input.value);
                input.value = "";
            } else if (scanned) {
                event.preventDefault();
                event.stopPropagation();
                if (scanned.value !== undefined) {
                    target.value = scanned.value;
                    target.dispatchEvent(new Event("input", { bubbles: true }));
                    target.dispatchEvent(new Event("change", { bubbles: true }));
                }
                input.focus();
                enqueue(scanned.text);
            } else if (target.matches("input[data-field]")) {
                // Sửa xong số lượng/đơn giá, nhấn Enter để quét tiếp thay vì gửi form.
                event.preventDefault();
                input.focus();
            }
            return;
        }
        if (event.key.length !== 1 || event.repeat) { burst = null; return; } // Giữ phím không phải là quét.
        if (!burst || burst.target !== target || event.timeStamp - burst.last > maxGap)
            burst = { target, text: "", value: target.matches("input, select, textarea") ? target.value : undefined };
        burst.text += event.key;
        burst.last = event.timeStamp;
    }, true);
})();
