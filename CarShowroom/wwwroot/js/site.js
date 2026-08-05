// Mobile UX helpers for CarShowroom
(function () {
    function isMobile() {
        return window.matchMedia('(max-width: 991.98px)').matches;
    }

    function hasFilledInputs(root) {
        return Array.from(root.querySelectorAll('input, select, textarea')).some(function (el) {
            if (el.type === 'hidden' || el.type === 'submit' || el.type === 'button') return false;
            return ((el.value || '').trim()).length > 0;
        });
    }

    function getFilledFilters(form) {
        return Array.from(form.querySelectorAll('input, select, textarea'))
            .filter(function (el) {
                if (el.type === 'hidden' || el.type === 'submit' || el.type === 'button') return false;
                return ((el.value || '').trim()).length > 0;
            })
            .map(function (el) {
                return {
                    name: el.getAttribute('name') || '',
                    value: (el.value || '').trim(),
                    placeholder: el.getAttribute('placeholder') || el.name || 'فیلتر'
                };
            });
    }

    window.showAppToast = function (message, type) {
        var existing = document.querySelector('.app-toast');
        if (existing) existing.remove();

        var toast = document.createElement('div');
        toast.className = 'app-toast' + (type ? ' app-toast-' + type : '');
        toast.textContent = message;
        document.body.appendChild(toast);

        requestAnimationFrame(function () {
            toast.classList.add('is-visible');
        });

        setTimeout(function () {
            toast.classList.remove('is-visible');
            setTimeout(function () { toast.remove(); }, 220);
        }, 1800);
    };

    function copyText(text) {
        if (!text || text === '—') return Promise.reject();
        if (navigator.clipboard && navigator.clipboard.writeText) {
            return navigator.clipboard.writeText(text);
        }
        return new Promise(function (resolve, reject) {
            var area = document.createElement('textarea');
            area.value = text;
            area.setAttribute('readonly', '');
            area.style.position = 'fixed';
            area.style.opacity = '0';
            document.body.appendChild(area);
            area.select();
            try {
                document.execCommand('copy') ? resolve() : reject();
            } catch (e) {
                reject(e);
            } finally {
                area.remove();
            }
        });
    }

    function setupSearchToggles() {
        if (!isMobile()) return;

        var iconSearch =
            '<svg class="search-icon-svg" xmlns="http://www.w3.org/2000/svg" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="11" cy="11" r="7"></circle><line x1="21" y1="21" x2="16.65" y2="16.65"></line></svg>';
        var iconClose =
            '<svg class="search-icon-svg" xmlns="http://www.w3.org/2000/svg" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18"></line><line x1="6" y1="6" x2="18" y2="18"></line></svg>';

        document.querySelectorAll('.search-box').forEach(function (box) {
            if (box.dataset.searchToggleReady === '1') return;
            box.dataset.searchToggleReady = '1';

            var form = box.querySelector('.search-form');
            if (!form) return;

            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'btn-toggle-search btn-search-icon';
            btn.setAttribute('aria-label', 'جستجو');
            btn.setAttribute('title', 'جستجو');

            function setOpen(open) {
                box.classList.toggle('is-open', open);
                btn.classList.toggle('is-active', open);
                btn.setAttribute('aria-expanded', open ? 'true' : 'false');
                /* Icon-only magnifying glass / close (SVG — works even if Bootstrap Icons fail) */
                btn.innerHTML = open ? iconClose : iconSearch;
            }

            setOpen(hasFilledInputs(form));

            var header = box.closest('.container, .container-fluid, main, .main-content')?.querySelector('.page-header')
                || document.querySelector('.page-header');
            if (header) {
                header.classList.add('has-search-toggle');
                header.appendChild(btn);
            } else {
                box.insertBefore(btn, form);
            }

            btn.addEventListener('click', function () {
                var open = !box.classList.contains('is-open');
                setOpen(open);
                if (open) {
                    var input = form.querySelector('input:not([type="hidden"]), select, textarea');
                    if (input) input.focus();
                    box.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
                }
            });
        });
    }

    function setupFilterToggles() {
        if (!isMobile()) return;

        document.querySelectorAll('.filter-card').forEach(function (card) {
            if (card.dataset.filterToggleReady === '1') return;
            card.dataset.filterToggleReady = '1';

            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'btn-toggle-filter';

            function setOpen(open) {
                card.classList.toggle('is-open', open);
                btn.classList.toggle('is-active', open);
                btn.setAttribute('aria-expanded', open ? 'true' : 'false');
                btn.innerHTML = open
                    ? '<i class="bi bi-x-lg" aria-hidden="true"></i><span class="toggle-label">بستن فیلترها</span>'
                    : '<i class="bi bi-funnel" aria-hidden="true"></i><span class="toggle-label">فیلتر / جستجو</span>';
            }

            setOpen(hasFilledInputs(card));
            card.insertBefore(btn, card.firstChild);

            btn.addEventListener('click', function () {
                var open = !card.classList.contains('is-open');
                setOpen(open);
                if (open) {
                    var input = card.querySelector('input:not([type="hidden"]), select, textarea');
                    if (input) input.focus();
                }
            });
        });
    }

    function setupActiveSearchChips() {
        if (!isMobile()) return;

        document.querySelectorAll('.search-box').forEach(function (box) {
            if (box.dataset.searchChipReady === '1') return;
            box.dataset.searchChipReady = '1';

            var form = box.querySelector('.search-form');
            if (!form) return;

            var filters = getFilledFilters(form);
            if (!filters.length) return;

            var clearHref = form.getAttribute('action') || window.location.pathname;
            var bar = document.createElement('div');
            bar.className = 'active-filter-bar';

            filters.forEach(function (f) {
                var chip = document.createElement('span');
                chip.className = 'active-filter-chip';
                chip.innerHTML = '<i class="bi bi-funnel"></i> <strong></strong>';
                chip.querySelector('strong').textContent = f.value;
                bar.appendChild(chip);
            });

            var clear = document.createElement('a');
            clear.href = clearHref;
            clear.className = 'active-filter-clear';
            clear.innerHTML = '<i class="bi bi-x-lg"></i> پاک کردن';
            bar.appendChild(clear);

            box.insertAdjacentElement('afterend', bar);
        });
    }

    function setupCardTap() {
        document.querySelectorAll('.tap-card[data-details-url]').forEach(function (card) {
            if (card.dataset.tapReady === '1') return;
            card.dataset.tapReady = '1';
            card.style.cursor = 'pointer';

            card.addEventListener('click', function (e) {
                if (e.target.closest('a, button, .btn-action, .copyable, .phone-link, input, select, textarea, label')) {
                    return;
                }
                var url = card.getAttribute('data-details-url');
                if (url) {
                    saveScrollPosition();
                    window.location.href = url;
                }
            });
        });
    }

    function setupCopyables() {
        document.querySelectorAll('.copyable[data-copy]').forEach(function (el) {
            if (el.dataset.copyReady === '1') return;
            el.dataset.copyReady = '1';

            if (!el.querySelector('.copy-hint')) {
                var hint = document.createElement('i');
                hint.className = 'bi bi-clipboard copy-hint';
                hint.setAttribute('aria-hidden', 'true');
                el.appendChild(hint);
            }

            el.addEventListener('click', function (e) {
                e.preventDefault();
                e.stopPropagation();
                var text = el.getAttribute('data-copy') || '';
                copyText(text).then(function () {
                    showAppToast('کپی شد', 'success');
                }).catch(function () {
                    showAppToast('کپی نشد', 'error');
                });
            });
        });
    }

    function setupPhoneLinks() {
        document.querySelectorAll('a.phone-link').forEach(function (link) {
            if (link.dataset.phoneReady === '1') return;
            link.dataset.phoneReady = '1';
            link.addEventListener('click', function (e) {
                e.stopPropagation();
            });
        });
    }

    function scrollKey() {
        return 'list-scroll:' + window.location.pathname + window.location.search;
    }

    function saveScrollPosition() {
        try {
            sessionStorage.setItem(scrollKey(), String(window.scrollY || window.pageYOffset || 0));
        } catch (e) { /* ignore */ }
    }

    function restoreScrollPosition() {
        try {
            var raw = sessionStorage.getItem(scrollKey());
            if (raw == null) return;
            sessionStorage.removeItem(scrollKey());
            var y = parseInt(raw, 10);
            if (!isNaN(y) && y > 0) {
                setTimeout(function () { window.scrollTo(0, y); }, 40);
            }
        } catch (e) { /* ignore */ }
    }

    function setupScrollMemory() {
        document.querySelectorAll('.car-actions a, .customer-actions a, .document-actions a, .tap-card a.btn-action').forEach(function (link) {
            link.addEventListener('click', function () {
                saveScrollPosition();
            });
        });

        window.addEventListener('pagehide', saveScrollPosition);
        restoreScrollPosition();
    }

    function setupBackArrows() {
        document.querySelectorAll('.btn-back-header').forEach(function (btn) {
            if (!btn.getAttribute('aria-label')) {
                btn.setAttribute('aria-label', 'بازگشت');
            }
            if (!btn.getAttribute('title')) {
                btn.setAttribute('title', 'بازگشت');
            }
        });
    }

    function setupComboFields() {
        document.querySelectorAll('[data-combo]').forEach(function (wrap) {
            var input = wrap.querySelector('[data-combo-input]');
            var toggle = wrap.querySelector('.combo-toggle');
            var menu = wrap.querySelector('.combo-menu');
            if (!input || !toggle || !menu) return;

            var options = Array.from(menu.querySelectorAll('li[data-value]'));

            function open() {
                wrap.classList.add('is-open');
                menu.hidden = false;
                filter();
            }

            function close() {
                wrap.classList.remove('is-open');
                menu.hidden = true;
                options.forEach(function (li) { li.classList.remove('is-active'); });
            }

            function filter() {
                var q = (input.value || '').trim().toLowerCase();
                var visible = 0;
                options.forEach(function (li) {
                    var text = (li.getAttribute('data-value') || '').toLowerCase();
                    var show = !q || text.indexOf(q) !== -1;
                    li.hidden = !show;
                    if (show) visible++;
                });
                var empty = menu.querySelector('.combo-empty');
                if (empty) {
                    empty.hidden = options.length > 0 && visible > 0;
                    if (options.length > 0 && visible === 0) {
                        empty.hidden = false;
                        empty.textContent = 'موردی پیدا نشد — می‌توانید همین متن را ثبت کنید';
                    } else if (options.length === 0) {
                        empty.hidden = false;
                        empty.textContent = 'هنوز موردی ثبت نشده — آزاد بنویسید';
                    }
                }
            }

            toggle.addEventListener('click', function (e) {
                e.preventDefault();
                e.stopPropagation();
                if (menu.hidden) open();
                else close();
                input.focus();
            });

            input.addEventListener('focus', function () {
                if (options.length) open();
            });

            input.addEventListener('input', function () {
                if (menu.hidden) open();
                else filter();
            });

            input.addEventListener('keydown', function (e) {
                var visible = options.filter(function (li) { return !li.hidden; });
                var active = menu.querySelector('li.is-active');
                var idx = active ? visible.indexOf(active) : -1;

                if (e.key === 'ArrowDown') {
                    e.preventDefault();
                    if (menu.hidden) open();
                    if (active) active.classList.remove('is-active');
                    idx = Math.min(idx + 1, visible.length - 1);
                    if (visible[idx]) {
                        visible[idx].classList.add('is-active');
                        visible[idx].scrollIntoView({ block: 'nearest' });
                    }
                } else if (e.key === 'ArrowUp') {
                    e.preventDefault();
                    if (active) active.classList.remove('is-active');
                    idx = Math.max(idx - 1, 0);
                    if (visible[idx]) {
                        visible[idx].classList.add('is-active');
                        visible[idx].scrollIntoView({ block: 'nearest' });
                    }
                } else if (e.key === 'Enter' && active && !menu.hidden) {
                    e.preventDefault();
                    input.value = active.getAttribute('data-value') || '';
                    close();
                } else if (e.key === 'Escape') {
                    close();
                }
            });

            menu.addEventListener('mousedown', function (e) {
                var li = e.target.closest('li[data-value]');
                if (!li) return;
                e.preventDefault();
                input.value = li.getAttribute('data-value') || '';
                input.dispatchEvent(new Event('input', { bubbles: true }));
                close();
            });

            document.addEventListener('click', function (e) {
                if (!wrap.contains(e.target)) close();
            });
        });
    }

    document.addEventListener('DOMContentLoaded', function () {
        setupSearchToggles();
        setupFilterToggles();
        setupActiveSearchChips();
        setupCardTap();
        setupCopyables();
        setupPhoneLinks();
        setupScrollMemory();
        setupBackArrows();
        setupComboFields();
    });
})();
