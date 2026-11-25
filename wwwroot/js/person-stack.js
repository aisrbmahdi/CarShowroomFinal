(function () {
    'use strict';

    function setOpen(stack, open) {
        stack.classList.toggle('is-open', open);
        var btn = stack.querySelector('.stack-toggle');
        if (!btn) return;
        var more = parseInt(btn.getAttribute('data-more') || '0', 10);
        var label = btn.querySelector('.stack-toggle-label');
        if (!label) return;
        if (open) {
            label.textContent = 'بستن لیست';
            btn.setAttribute('aria-expanded', 'true');
        } else {
            label.textContent = more > 0
                ? ('مشاهده ' + more + ' مورد دیگر')
                : 'مشاهده موارد دیگر';
            btn.setAttribute('aria-expanded', 'false');
        }
    }

    function renderCarItems(panel, items) {
        if (!items || !items.length) {
            panel.innerHTML = '<div class="bk-modal-empty" style="padding:16px;text-align:center;color:#94a3b8;">مورد دیگری نیست</div>';
            return;
        }
        panel.innerHTML = items.map(function (it) {
            var tags = '';
            if (it.positionId === 1) tags = '<span class="stack-tag in">پارکینگ</span>';
            else if (it.positionId === 2) tags = '<span class="stack-tag out">خارج</span>';
            var meta = '<span class="mono">' + escapeHtml(it.chassis || '') + '</span>';
            if (it.color) meta += '<span>' + escapeHtml(it.color) + '</span>';
            if (it.model) meta += '<span>مدل ' + escapeHtml(it.model) + '</span>';
            return '<a class="stack-sibling" href="' + escapeAttr(it.url) + '">' +
                '<div class="stack-sibling-main">' +
                '<div class="stack-sibling-title"><span>' + escapeHtml(it.name || 'خودرو') + '</span>' + tags + '</div>' +
                '<div class="stack-sibling-meta">' + meta + '</div></div>' +
                '<span class="stack-sibling-go"><i class="bi bi-arrow-left"></i></span></a>';
        }).join('');
    }

    function renderDocItems(panel, items) {
        if (!items || !items.length) {
            panel.innerHTML = '<div style="padding:16px;text-align:center;color:#94a3b8;">مورد دیگری نیست</div>';
            return;
        }
        panel.innerHTML = items.map(function (it) {
            var meta = '';
            if (it.chassis) meta += '<span class="mono">' + escapeHtml(it.chassis) + '</span>';
            if (it.signing) meta += '<span>تنظیم: ' + escapeHtml(it.signing) + '</span>';
            var title = it.carName || ('سند #' + String(it.id));
            return '<a class="stack-sibling" href="' + escapeAttr(it.url) + '">' +
                '<div class="stack-sibling-main">' +
                '<div class="stack-sibling-title"><span>' + escapeHtml(title) + '</span>' +
                '<span class="stack-tag">' + escapeHtml(it.typeName || 'بدون نوع') + '</span></div>' +
                '<div class="stack-sibling-meta">' + meta + '</div></div>' +
                '<span class="stack-sibling-go"><i class="bi bi-arrow-left"></i></span></a>';
        }).join('');
    }

    function renderCustomerItems(panel, items) {
        if (!items || !items.length) {
            panel.innerHTML = '<div style="padding:16px;text-align:center;color:#94a3b8;">مورد دیگری نیست</div>';
            return;
        }
        panel.innerHTML = items.map(function (it) {
            var typeClass = it.typeCode === 2 ? 'stack-tag buyer' : 'stack-tag seller';
            var meta = '';
            if (it.phone) meta += '<span dir="ltr">' + escapeHtml(it.phone) + '</span>';
            if (it.chassis) meta += '<span class="mono">' + escapeHtml(it.chassis) + '</span>';
            return '<a class="stack-sibling" href="' + escapeAttr(it.url) + '">' +
                '<div class="stack-sibling-main">' +
                '<div class="stack-sibling-title"><span>' + escapeHtml(it.name || 'مشتری') + '</span>' +
                '<span class="' + typeClass + '">' + escapeHtml(it.type || '') + '</span></div>' +
                '<div class="stack-sibling-meta">' + meta + '</div></div>' +
                '<span class="stack-sibling-go"><i class="bi bi-arrow-left"></i></span></a>';
        }).join('');
    }

    function escapeHtml(s) {
        return String(s).replace(/[&<>"']/g, function (c) {
            return ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c];
        });
    }

    function escapeAttr(s) {
        return escapeHtml(s).replace(/`/g, '');
    }

    function loadSiblings(stack) {
        var panel = stack.querySelector('.stack-panel');
        if (!panel || panel.dataset.loaded === '1') return Promise.resolve();

        var url = panel.getAttribute('data-siblings-url');
        if (!url) {
            panel.dataset.loaded = '1';
            return Promise.resolve();
        }

        panel.innerHTML = '<div style="padding:16px;text-align:center;color:#64748b;font-size:13px;">در حال بارگذاری…</div>';
        return fetch(url, { headers: { 'Accept': 'application/json' }, credentials: 'same-origin' })
            .then(function (r) { return r.json(); })
            .then(function (data) {
                var kind = panel.getAttribute('data-kind') || 'car';
                if (kind === 'doc') renderDocItems(panel, data.items || []);
                else if (kind === 'customer') renderCustomerItems(panel, data.items || []);
                else renderCarItems(panel, data.items || []);
                panel.dataset.loaded = '1';
            })
            .catch(function () {
                panel.innerHTML = '<div style="padding:16px;text-align:center;color:#c0392b;font-size:13px;">بارگذاری ناموفق بود</div>';
            });
    }

    function toggleStack(stack) {
        if (!stack || !stack.classList.contains('is-multi')) return;
        var willOpen = !stack.classList.contains('is-open');
        if (willOpen) {
            loadSiblings(stack).then(function () { setOpen(stack, true); });
        } else {
            setOpen(stack, false);
        }
    }

    document.addEventListener('click', function (e) {
        var toggle = e.target.closest('.stack-toggle');
        if (toggle) {
            e.preventDefault();
            e.stopPropagation();
            toggleStack(toggle.closest('.person-stack'));
            return;
        }

        var stack = e.target.closest('.person-stack.is-multi');
        if (!stack) return;

        if (e.target.closest('a, button, .btn-action, .copyable, .phone-link, input, select, textarea, label, .stack-panel, .stack-sibling')) {
            return;
        }

        e.preventDefault();
        e.stopPropagation();
        toggleStack(stack);
    });
})();
