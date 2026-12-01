(() => {
    "use strict";
    // Chỉ hiện vị trí của kho đã chọn. Máy chủ cũng bỏ vị trí không thuộc kho.
    const form = document.getElementById("stock-card-filter");
    if (!form) return;
    const warehouse = form.querySelector("#warehouseId");
    const location = form.querySelector("#locationId");
    const filter = () => {
        [...location.options].forEach((option) => {
            option.hidden = option.value !== "" && warehouse.value !== "" && option.dataset.warehouse !== warehouse.value;
        });
        if (location.selectedOptions[0]?.hidden) location.value = "";
    };
    warehouse.addEventListener("change", filter);
    filter();
})();
