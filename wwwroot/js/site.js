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
                if (e.target.closest('a, button, .btn-action, .copyable, .phone-link, input, select, textarea, label, .stack-toggle, .stack-panel, .stack-sibling, .person-count-pill')) {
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

    function recentKey(form) {
        return 'jh-recent:' + (form.getAttribute('data-recent-key') || 'search');
    }

    function readRecent(key) {
        try {
            var raw = localStorage.getItem(key);
            var arr = raw ? JSON.parse(raw) : [];
            return Array.isArray(arr) ? arr.filter(Boolean).slice(0, 6) : [];
        } catch (e) {
            return [];
        }
    }

    function writeRecent(key, value) {
        var v = (value || '').trim();
        if (!v || v.length < 2) return;
        var list = readRecent(key).filter(function (x) { return x !== v; });
        list.unshift(v);
        try {
            localStorage.setItem(key, JSON.stringify(list.slice(0, 6)));
        } catch (e) { /* ignore */ }
    }

    function setupRecentSearches() {
        document.querySelectorAll('.js-search-form[data-recent-key]').forEach(function (form) {
            var key = recentKey(form);
            var host = form.parentElement
                ? form.parentElement.querySelector('.search-recent')
                : null;
            if (!host) host = form.querySelector('.search-recent');
            if (!host) return;

            var items = readRecent(key);
            if (!items.length) {
                host.hidden = true;
                host.innerHTML = '';
                return;
            }

            host.hidden = false;
            host.innerHTML = items.map(function (t) {
                return '<button type="button" class="js-recent-item" data-value="' +
                    t.replace(/"/g, '&quot;') + '">' + t + '</button>';
            }).join('');

            host.querySelectorAll('.js-recent-item').forEach(function (btn) {
                btn.addEventListener('click', function () {
                    var val = btn.getAttribute('data-value') || '';
                    var inputs = Array.from(form.querySelectorAll('.js-search-input, input[name="q"], input[name="searchString"]'));
                    if (!inputs.length) return;
                    inputs.forEach(function (inp) { inp.value = ''; });
                    // Prefer national-code-sized values into the first field; otherwise first field
                    var target = inputs[0];
                    if (/^\d{5,}$/.test(val) && inputs.length > 1) target = inputs[0];
                    else if (!/^\d+$/.test(val) && inputs.length > 1 && inputs[1]) target = inputs[1];
                    target.value = val;
                    form.requestSubmit ? form.requestSubmit() : form.submit();
                });
            });

            form.addEventListener('submit', function () {
                var inputs = Array.from(form.querySelectorAll('.js-search-input, input[name="q"], input[name="searchString"]'));
                var filled = inputs.map(function (i) { return (i.value || '').trim(); }).filter(Boolean);
                if (filled.length) writeRecent(key, filled[0]);
                clearSoftNavPageCache();
                showListLoading();
                markBusy(form.querySelector('.btn-search, button[type="submit"]'));
            });
        });
    }

    function showListLoading() {
        document.body.classList.add('is-navigating');
        var grid = document.querySelector('[data-list-grid], .js-list-grid');
        if (!grid || grid.dataset.skeletonShown === '1') return;
        grid.dataset.skeletonShown = '1';
        grid.classList.add('list-loading-overlay');
        var sk = document.createElement('div');
        sk.className = 'list-skeleton';
        sk.innerHTML = '<div class="list-skeleton-card"></div><div class="list-skeleton-card"></div><div class="list-skeleton-card"></div>';
        // Keep skeleton outside soft-nav-region so page snapshots stay clean.
        var region = grid.closest('[data-soft-nav-region]');
        var anchor = region || grid;
        if (anchor.parentNode) anchor.parentNode.insertBefore(sk, anchor);
    }

    function clearListLoading() {
        document.body.classList.remove('is-navigating');
        document.querySelectorAll('.list-skeleton').forEach(function (el) { el.remove(); });
        document.querySelectorAll('[data-list-grid], .js-list-grid').forEach(function (grid) {
            grid.classList.remove('list-loading-overlay');
            delete grid.dataset.skeletonShown;
        });
    }

    var softNavAbort = null;
    var softNavSeq = 0;
    /** Page-identity cache (ignores after/before cursors) so Prev does not re-hit SQL. */
    var softNavPageCache = Object.create(null);
    var softNavPageCacheOrder = [];
    var SOFT_NAV_CACHE_MAX = 24;

    function rebindListUi() {
        setupCardTap();
        setupCopyables();
        setupPhoneLinks();
        setupRecentSearches();
        setupActiveSearchChips();
        setupSearchToggles();
        setupFilterToggles();
    }

    /** Same list page whether opened via after= (next) or before= (prev). */
    function softNavPageKey(url) {
        try {
            var u = new URL(url, window.location.origin);
            u.searchParams.delete('after');
            u.searchParams.delete('before');
            return u.pathname + u.search;
        } catch (e) {
            return String(url || '');
        }
    }

    function clearSoftNavPageCache() {
        softNavPageCache = Object.create(null);
        softNavPageCacheOrder = [];
    }

    function putSoftNavPageCache(key, entry) {
        if (!key || !entry) return;
        if (!softNavPageCache[key]) {
            softNavPageCacheOrder.push(key);
            while (softNavPageCacheOrder.length > SOFT_NAV_CACHE_MAX) {
                var evict = softNavPageCacheOrder.shift();
                if (evict) delete softNavPageCache[evict];
            }
        }
        softNavPageCache[key] = entry;
    }

    function snapshotCurrentSoftNavPage() {
        // Never snapshot mid-flight loading UI (skeleton / dimmed grid).
        if (document.body.classList.contains('is-navigating')) return;
        var region = document.querySelector('[data-soft-nav-region]');
        var main = document.querySelector('main[role="main"]');
        if (!region && !main) return;
        putSoftNavPageCache(softNavPageKey(window.location.href), {
            regionHtml: region ? region.outerHTML : null,
            mainHtml: !region && main ? main.innerHTML : null,
            title: document.title
        });
    }

    function applySoftNavCacheEntry(entry) {
        var oldMain = document.querySelector('main[role="main"]');
        if (!oldMain || !entry) return false;

        if (entry.regionHtml) {
            var oldRegion = oldMain.querySelector('[data-soft-nav-region]');
            if (!oldRegion) return false;
            var wrap = document.createElement('div');
            wrap.innerHTML = entry.regionHtml;
            var nextRegion = wrap.firstElementChild;
            if (!nextRegion) return false;
            oldRegion.replaceWith(nextRegion);
        } else if (entry.mainHtml != null) {
            oldMain.innerHTML = entry.mainHtml;
        } else {
            return false;
        }

        if (entry.title) document.title = entry.title;
        return true;
    }

    /** Swap only the list region so huge inline page CSS is never re-applied (main cause of UI freeze). */
    function applySoftNavDom(newMain, oldMain) {
        var newRegion = newMain.querySelector('[data-soft-nav-region]');
        var oldRegion = oldMain.querySelector('[data-soft-nav-region]');
        if (newRegion && oldRegion) {
            oldRegion.replaceWith(newRegion);
            return;
        }

        var newGrid = newMain.querySelector('[data-list-grid], .js-list-grid');
        var oldGrid = oldMain.querySelector('[data-list-grid], .js-list-grid');
        var newPag = newMain.querySelector('.pagination-nav');
        var oldPag = oldMain.querySelector('.pagination-nav');
        if (newGrid && oldGrid) {
            oldGrid.replaceWith(newGrid);
            // Pagination may live inside the grid (reports). After replaceWith, oldPag's
            // parent is still the detached oldGrid — replaceWith would MOVE newPag into
            // that detached tree and hide pagination from the live page.
            if (newPag && newGrid.contains(newPag)) {
                if (oldPag && oldPag.isConnected) oldPag.remove();
            } else if (oldPag && newPag) {
                oldPag.replaceWith(newPag);
            } else if (!oldPag && newPag) {
                newGrid.insertAdjacentElement('afterend', newPag);
            } else if (oldPag && !newPag) {
                oldPag.remove();
            }

            var newEmpty = newMain.querySelector('.empty-state');
            var oldEmpty = oldMain.querySelector('.empty-state');
            if (oldEmpty && newEmpty) oldEmpty.replaceWith(newEmpty);
            else if (oldEmpty && !newEmpty) oldEmpty.remove();
            else if (!oldEmpty && newEmpty) {
                var pag = oldMain.querySelector('.pagination-nav');
                if (pag && pag.isConnected) pag.insertAdjacentElement('afterend', newEmpty);
                else newGrid.insertAdjacentElement('afterend', newEmpty);
            }
            return;
        }

        oldMain.innerHTML = newMain.innerHTML;
    }

    function finishSoftNav(href, push) {
        if (push !== false) {
            history.pushState({ softNav: 1 }, '', href);
        }
        clearListLoading();
        rebindListUi();
        window.scrollTo({ top: 0, behavior: 'instant' in window ? 'instant' : 'auto' });
    }

    async function softNavigate(href, push) {
        var seq = ++softNavSeq;
        if (softNavAbort) {
            try { softNavAbort.abort(); } catch (e) { /* ignore */ }
            softNavAbort = null;
        }

        // Save the page we are leaving so Prev (before=) can reuse it without SQL.
        snapshotCurrentSoftNavPage();

        var cacheKey = softNavPageKey(href);
        var cached = softNavPageCache[cacheKey];
        if (cached && applySoftNavCacheEntry(cached)) {
            if (seq !== softNavSeq) return;
            finishSoftNav(href, push);
            return;
        }

        softNavAbort = typeof AbortController !== 'undefined' ? new AbortController() : null;
        showListLoading();
        try {
            var res = await fetch(href, {
                credentials: 'same-origin',
                signal: softNavAbort ? softNavAbort.signal : undefined,
                headers: {
                    'X-Requested-With': 'XMLHttpRequest',
                    'X-Soft-Nav': '1'
                }
            });
            if (!res.ok) throw new Error('soft-nav-http');
            var html = await res.text();
            if (seq !== softNavSeq) return;

            var doc = new DOMParser().parseFromString(html, 'text/html');
            var newMain = doc.querySelector('main[role="main"]');
            var oldMain = document.querySelector('main[role="main"]');
            if (!newMain || !oldMain) throw new Error('soft-nav-main');

            var newRegion = newMain.querySelector('[data-soft-nav-region]');
            var newTitleEl = doc.querySelector('title');
            var titleText = newTitleEl ? newTitleEl.textContent : document.title;
            putSoftNavPageCache(cacheKey, {
                regionHtml: newRegion ? newRegion.outerHTML : null,
                mainHtml: !newRegion ? newMain.innerHTML : null,
                title: titleText
            });

            applySoftNavDom(newMain, oldMain);
            if (newTitleEl) document.title = titleText;

            if (seq !== softNavSeq) return;
            finishSoftNav(href, push);
        } catch (err) {
            if (err && err.name === 'AbortError') return;
            if (seq !== softNavSeq) return;
            clearListLoading();
            location.href = href;
        }
    }

    function setupNavLoading() {
        document.addEventListener('click', function (e) {
            var soft = e.target.closest('.pagination-nav a.page-link, .pagination-nav a[data-soft-page], .search-form a.btn-show-all, .toolbar .btn-group-custom a.btn');
            if (!soft) return;
            var href = soft.getAttribute('href');
            if (!href || href.charAt(0) === '#' || soft.classList.contains('disabled')) return;
            if (e.metaKey || e.ctrlKey || e.shiftKey || e.altKey || soft.target === '_blank') return;

            // Soft-swap list pages: keep chrome, swap list region — feels instant on next/prev.
            if (soft.closest('.pagination-nav') && window.fetch) {
                e.preventDefault();
                softNavigate(soft.href, true);
                return;
            }
            clearSoftNavPageCache();
            showListLoading();
        });

        window.addEventListener('popstate', function () {
            if (!window.fetch) return;
            softNavigate(location.href, false);
        });
    }

    /** Prefetch list tabs on hover/touch so switching feels instant without cutting data. */
    function setupNavPrefetch() {
        var prefetched = Object.create(null);
        function prefetch(href) {
            if (!href || prefetched[href]) return;
            prefetched[href] = 1;
            if (window.fetch) {
                fetch(href, {
                    credentials: 'same-origin',
                    headers: { 'Purpose': 'prefetch', 'X-Requested-With': 'prefetch' }
                }).catch(function () { /* ignore */ });
                return;
            }
            var link = document.createElement('link');
            link.rel = 'prefetch';
            link.href = href;
            document.head.appendChild(link);
        }

        // Do NOT prefetch pagination — each list page hits SQL; hover storms made page switches feel stuck.
        var selectors = [
            '.navbar .nav-link[href]',
            '.mobile-bottom-nav a[href]'
        ].join(',');

        document.querySelectorAll(selectors).forEach(function (a) {
            var href = a.getAttribute('href');
            if (!href || href.charAt(0) === '#' || href.indexOf('Logout') >= 0) return;
            a.addEventListener('pointerenter', function () { prefetch(href); }, { passive: true });
            a.addEventListener('touchstart', function () { prefetch(href); }, { passive: true });
        });
    }

    function markBusy(el) {
        if (!el) return;
        el.classList.add('is-busy');
        el.setAttribute('disabled', 'disabled');
    }

    function setupBusyForms() {
        document.querySelectorAll('form[method="post"], form.js-busy-form').forEach(function (form) {
            if (form.dataset.busyReady === '1') return;
            form.dataset.busyReady = '1';
            form.addEventListener('submit', function () {
                var btns = form.querySelectorAll('button[type="submit"], .btn-submit, input[type="submit"]');
                btns.forEach(markBusy);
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
        setupRecentSearches();
        setupNavLoading();
        setupNavPrefetch();
        setupBusyForms();
    });
})();
