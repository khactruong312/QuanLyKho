(() => {
  const form = document.getElementById('productEditorForm');
  if (!form) return;
  const warehouse = document.getElementById('DefaultWarehouseId');
  const location = document.getElementById('DefaultLocationId');
  const syncLocations = () => {
    if (!warehouse || !location) return;
    for (const option of location.options) {
      if (!option.value) continue;
      option.hidden = option.dataset.warehouse !== warehouse.value;
      option.disabled = option.hidden;
    }
    if (location.selectedOptions[0]?.disabled) location.value = '';
    location.disabled = !warehouse.value;
  };
  warehouse?.addEventListener('change', syncLocations);
  syncLocations();

  const upload = document.getElementById('ImageUpload');
  const preview = document.getElementById('productImagePreview');
  const placeholder = document.getElementById('productImagePlaceholder');
  let objectUrl;
  upload?.addEventListener('change', () => {
    if (objectUrl) URL.revokeObjectURL(objectUrl);
    const file = upload.files?.[0];
    if (!file) { preview.classList.add('is-hidden'); placeholder.classList.remove('is-hidden'); return; }
    if (file.size > 5 * 1024 * 1024 || !['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
      upload.setCustomValidity('Chỉ chọn ảnh JPG, PNG hoặc WebP tối đa 5 MB.');
      upload.reportValidity();
      preview.classList.add('is-hidden'); placeholder.classList.remove('is-hidden');
      return;
    }
    upload.setCustomValidity('');
    objectUrl = URL.createObjectURL(file);
    preview.src = objectUrl;
    preview.classList.remove('is-hidden');
    placeholder.classList.add('is-hidden');
  });

  form.addEventListener('submit', (event) => {
    if (!form.checkValidity() || (window.jQuery && !window.jQuery(form).valid())) {
      event.preventDefault();
      form.reportValidity();
      return;
    }
    const button = document.getElementById('productSaveButton');
    button.disabled = true;
    document.getElementById('productSaveText').textContent = 'Đang lưu...';
    document.getElementById('productSaveSpinner').classList.remove('is-hidden');
  });
})();
