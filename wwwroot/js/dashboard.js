// Trang tổng quan: biểu đồ nhập/xuất, chọn kỳ, tải CSV và in.
(() => {
    "use strict";

    const drawTurnover = () => {
        const canvas = document.getElementById("turnoverChartCanvas");
        if (!canvas || !window.Chart) return;
        const sans = (size) => ({ family: "'Inter', sans-serif", size });
        const mono = (size) => ({ family: "'JetBrains Mono', monospace", size });
        const full = new Intl.NumberFormat("vi-VN", { maximumFractionDigits: 0 });
        const short = new Intl.NumberFormat("vi-VN", { maximumFractionDigits: 1 });
        const axisValue = (value) => {
            if (value >= 1e9) return `${short.format(value / 1e9)} Tỷ`;
            if (value >= 1e6) return `${short.format(value / 1e6)} Tr`;
            return full.format(value);
        };
        const bar = (label, values, color) => ({
            type: "bar", label, data: JSON.parse(values), backgroundColor: color,
            borderRadius: 4, barPercentage: 0.6, categoryPercentage: 0.8, order: 2
        });

        new window.Chart(canvas, {
            type: "bar",
            data: {
                labels: JSON.parse(canvas.dataset.labels),
                datasets: [
                    bar("Giá trị Nhập", canvas.dataset.imports, "#1e3a8a"),
                    bar("Giá trị Xuất", canvas.dataset.exports, "#d97706"),
                    {
                        type: "line", label: "Trung bình Nhập - Xuất", data: JSON.parse(canvas.dataset.averages),
                        borderColor: "#0051d5", borderWidth: 2, pointBackgroundColor: "#0051d5", pointRadius: 4, tension: 0.3, order: 1
                    }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                animation: false,
                interaction: { mode: "index", intersect: false },
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        backgroundColor: "#0d1c2e", titleFont: sans(12), bodyFont: mono(12), padding: 10,
                        callbacks: { label: (item) => `${item.dataset.label}: ${full.format(item.parsed.y)} đ` }
                    }
                },
                scales: {
                    x: { grid: { display: false }, ticks: { font: sans(11), color: "#5d5e6a" } },
                    y: { beginAtZero: true, grid: { color: "#e6eeff" }, ticks: { font: mono(11), color: "#5d5e6a", callback: axisValue } }
                }
            }
        });
    };

    const exportCsv = () => {
        const cell = (text) => `"${(text || "").replace(/"/g, '""')}"`;
        const rows = [...document.querySelectorAll("[data-value]")].map((item) => `${cell(item.dataset.name)},${cell(item.dataset.value)}`);
        const blob = new Blob(["\uFEFF" + ["Chỉ số,Giá trị", ...rows].join("\r\n")], { type: "text/csv;charset=utf-8" });
        const link = document.createElement("a");
        link.href = URL.createObjectURL(blob);
        // sv-SE cho định dạng yyyy-MM-dd; dùng ngày Việt Nam thay vì ngày UTC.
        link.download = `tong-quan-kho-${new Date().toLocaleDateString("sv-SE", { timeZone: "Asia/Ho_Chi_Minh" })}.csv`;
        link.click();
        URL.revokeObjectURL(link.href);
    };

    const setupCustomPeriod = () => {
        const panel = document.getElementById("customPeriod");
        const form = document.getElementById("customPeriodForm");
        if (!panel || !form) return;
        const { from, to } = form.elements;
        const check = () => to.setCustomValidity(from.value && to.value && from.value > to.value ? "Đến ngày phải bằng hoặc sau Từ ngày." : "");
        from.addEventListener("input", check);
        to.addEventListener("input", check);
        document.addEventListener("click", (event) => { if (!panel.contains(event.target)) panel.open = false; });
        panel.addEventListener("keydown", (event) => {
            if (event.key !== "Escape" || !panel.open) return;
            panel.open = false;
            panel.querySelector("summary").focus();
        });
    };

    document.getElementById("btnExportCsv")?.addEventListener("click", exportCsv);
    document.getElementById("btnPrintOverview")?.addEventListener("click", () => window.print());
    setupCustomPeriod();
    drawTurnover();
})();
