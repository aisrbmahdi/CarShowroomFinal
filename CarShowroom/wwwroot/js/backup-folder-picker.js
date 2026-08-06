(function () {
    'use strict';

    var modal = document.getElementById('folderModal');
    var listEl = document.getElementById('browseList');
    var pathLabel = document.getElementById('browsePathLabel');
    var errEl = document.getElementById('browseError');
    var btnUp = document.getElementById('btnBrowseUp');
    var btnSelect = document.getElementById('btnSelectFolder');
    var folderInput = document.getElementById('folderPath');
    var currentPath = '';
    var parentPath = null;

    if (!modal || !listEl) return;

    function openModal() {
        modal.classList.add('show');
        modal.setAttribute('aria-hidden', 'false');
        loadBrowse('');
    }

    function closeModal() {
        modal.classList.remove('show');
        modal.setAttribute('aria-hidden', 'true');
    }

    function showError(msg) {
        if (!errEl) return;
        if (!msg) {
            errEl.hidden = true;
            errEl.textContent = '';
            return;
        }
        errEl.hidden = false;
        errEl.textContent = msg;
    }

    function loadBrowse(path) {
        showError('');
        listEl.innerHTML = '<div class="bk-modal-empty">در حال بارگذاری…</div>';
        btnSelect.disabled = true;
        var url = '/Backup/Browse' + (path ? ('?path=' + encodeURIComponent(path)) : '');
        fetch(url, { headers: { 'Accept': 'application/json' } })
            .then(function (r) { return r.json(); })
            .then(function (data) {
                if (!data.ok) {
                    listEl.innerHTML = '';
                    showError(data.error || 'خطا در خواندن پوشه‌ها');
                    return;
                }
                currentPath = data.path || '';
                parentPath = data.parent || null;
                pathLabel.textContent = currentPath || 'درایوها';
                btnUp.disabled = !parentPath && !!currentPath ? false : !parentPath;
                // at drives root: no parent
                if (!currentPath) btnUp.disabled = true;
                else btnUp.disabled = !parentPath;

                btnSelect.disabled = !currentPath;

                var items = data.items || [];
                if (!items.length) {
                    listEl.innerHTML = '<div class="bk-modal-empty">پوشه‌ای داخل این مسیر نیست — می‌توانید همین پوشه را انتخاب کنید.</div>';
                    return;
                }
                listEl.innerHTML = '';
                items.forEach(function (it) {
                    var btn = document.createElement('button');
                    btn.type = 'button';
                    btn.className = 'bk-folder-item';
                    btn.innerHTML = '<i class="bi ' + (it.isDrive ? 'bi-hdd' : 'bi-folder-fill') + '"></i><span></span>';
                    btn.querySelector('span').textContent = it.label || it.name;
                    btn.addEventListener('click', function () {
                        loadBrowse(it.path);
                    });
                    listEl.appendChild(btn);
                });
            })
            .catch(function () {
                listEl.innerHTML = '';
                showError('ارتباط با سرور برقرار نشد.');
            });
    }

    document.getElementById('btnBrowse')?.addEventListener('click', openModal);
    document.getElementById('btnCloseModal')?.addEventListener('click', closeModal);
    document.getElementById('btnCloseModal2')?.addEventListener('click', closeModal);
    modal.addEventListener('click', function (e) {
        if (e.target === modal) closeModal();
    });
    btnUp?.addEventListener('click', function () {
        if (parentPath) loadBrowse(parentPath);
        else loadBrowse('');
    });
    btnSelect?.addEventListener('click', function () {
        if (!currentPath || !folderInput) return;
        folderInput.value = currentPath;
        folderInput.readOnly = true;
        closeModal();
    });
})();
