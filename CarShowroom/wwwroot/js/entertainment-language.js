(function () {
    'use strict';
    var pack = window.LANG_PACK;
    if (!pack || !pack.exercises || !pack.exercises.length) return;

    var progress = document.getElementById('langProgress');
    var bar = document.getElementById('langBar');
    var promptEl = document.getElementById('langPrompt');
    var body = document.getElementById('langBody');
    var msg = document.getElementById('langMsg');
    var nextBtn = document.getElementById('langNext');
    var heartsEl = document.getElementById('langHearts');
    var xpEl = document.getElementById('langXp');

    var i = 0, hearts = 3, xp = 0, waiting = false, matchState = null;

    function normalize(s) {
        return (s || '').toLowerCase().trim()
            .replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/ß/g, 'ss')
            .replace(/\s+/g, ' ');
    }

    function updateHud() {
        if (progress) progress.textContent = (i + 1) + ' / ' + pack.exercises.length;
        if (bar) bar.style.width = Math.round((i / pack.exercises.length) * 100) + '%';
        if (heartsEl) heartsEl.textContent = '❤'.repeat(Math.max(0, hearts)) + '♡'.repeat(Math.max(0, 3 - hearts));
        if (xpEl) xpEl.textContent = xp + ' XP';
    }

    function fail(text) {
        hearts--;
        updateHud();
        msg.textContent = text || 'اشتباه بود';
        msg.className = 'fun-msg err';
        if (hearts <= 0) {
            waiting = true;
            msg.textContent = 'جان‌ها تمام شد. دوباره تلاش کنید.';
            if (nextBtn) {
                nextBtn.style.display = '';
                nextBtn.textContent = 'شروع دوباره';
                nextBtn.onclick = function () { location.reload(); };
            }
        }
    }

    function ok(gain) {
        xp += gain || 10;
        updateHud();
        msg.textContent = 'آفرین! +' + (gain || 10) + ' XP';
        msg.className = 'fun-msg ok';
        waiting = true;
        if (nextBtn) {
            nextBtn.style.display = '';
            nextBtn.textContent = i + 1 >= pack.exercises.length ? 'پایان درس' : 'ادامه';
            nextBtn.onclick = advance;
        }
    }

    function advance() {
        waiting = false;
        i++;
        if (i >= pack.exercises.length) {
            finish();
            return;
        }
        render();
    }

    function finish() {
        if (bar) bar.style.width = '100%';
        var pts = Math.min(100, 30 + xp);
        promptEl.textContent = 'درس تمام شد';
        body.innerHTML = '<p class="text-muted mb-0">XP این درس: <strong>' + xp + '</strong></p>';
        msg.textContent = 'عالی! +' + pts + ' امتیاز به حساب سرگرمی اضافه شد';
        msg.className = 'fun-msg ok';
        if (nextBtn) {
            nextBtn.style.display = '';
            nextBtn.textContent = 'درس بعد';
            nextBtn.onclick = function () {
                var next = (pack.index + 1) % pack.total;
                location.href = '/Entertainment/LanguageLesson?lang=' + encodeURIComponent(pack.lang) + '&i=' + next;
            };
        }
        try {
            var key = 'fun-lang-' + pack.lang;
            var done = JSON.parse(localStorage.getItem(key) || '[]');
            if (done.indexOf(pack.index) < 0) done.push(pack.index);
            localStorage.setItem(key, JSON.stringify(done));
        } catch (e) { }
        if (window.funSubmitScore) window.funSubmitScore('lang-' + pack.lang, pts);
    }

    function renderMc(ex) {
        var wrap = document.createElement('div');
        wrap.className = 'fun-lang-opts';
        (ex.options || []).forEach(function (opt, idx) {
            var b = document.createElement('button');
            b.type = 'button';
            b.className = 'fun-lang-opt';
            b.textContent = opt;
            b.addEventListener('click', function () {
                if (waiting || hearts <= 0) return;
                if (idx === ex.correctIndex) ok(12);
                else fail('پاسخ درست: ' + (ex.options[ex.correctIndex] || ''));
            });
            wrap.appendChild(b);
        });
        body.appendChild(wrap);
    }

    function renderType(ex) {
        var row = document.createElement('div');
        row.className = 'fun-input-row';
        var inp = document.createElement('input');
        inp.type = 'text';
        inp.className = 'fun-input fun-lang-input';
        inp.placeholder = 'پاسخ را بنویسید…';
        inp.autocomplete = 'off';
        var btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'btn btn-primary btn-sm';
        btn.textContent = 'بررسی';
        function check() {
            if (waiting || hearts <= 0) return;
            if (normalize(inp.value) === normalize(ex.answer)) ok(15);
            else fail('پاسخ درست: ' + ex.answer);
        }
        btn.addEventListener('click', check);
        inp.addEventListener('keydown', function (e) {
            if (e.key === 'Enter') { e.preventDefault(); check(); }
        });
        row.appendChild(inp);
        row.appendChild(btn);
        body.appendChild(row);
        setTimeout(function () { inp.focus(); }, 50);
    }

    function renderMatch(ex) {
        var left = (ex.left || []).slice();
        var right = (ex.right || []).slice();
        var pairs = {};
        left.forEach(function (l, idx) { pairs[l] = right[idx]; });
        // shuffle right
        for (var r = right.length - 1; r > 0; r--) {
            var j = Math.floor(Math.random() * (r + 1));
            var t = right[r]; right[r] = right[j]; right[j] = t;
        }
        matchState = { selected: null, leftDone: {}, remain: left.length };

        var grid = document.createElement('div');
        grid.className = 'fun-lang-match';
        var colL = document.createElement('div');
        var colR = document.createElement('div');
        colL.className = colR.className = 'fun-lang-match-col';

        function makeChip(text, side) {
            var b = document.createElement('button');
            b.type = 'button';
            b.className = 'fun-lang-chip';
            b.textContent = text;
            b.dataset.side = side;
            b.dataset.val = text;
            b.addEventListener('click', function () {
                if (waiting || hearts <= 0 || b.classList.contains('done')) return;
                if (!matchState.selected) {
                    matchState.selected = b;
                    b.classList.add('picked');
                    return;
                }
                if (matchState.selected === b) {
                    b.classList.remove('picked');
                    matchState.selected = null;
                    return;
                }
                if (matchState.selected.dataset.side === side) {
                    matchState.selected.classList.remove('picked');
                    matchState.selected = b;
                    b.classList.add('picked');
                    return;
                }
                var a = matchState.selected;
                var leftVal = a.dataset.side === 'L' ? a.dataset.val : b.dataset.val;
                var rightVal = a.dataset.side === 'R' ? a.dataset.val : b.dataset.val;
                a.classList.remove('picked');
                matchState.selected = null;
                if (pairs[leftVal] === rightVal) {
                    a.classList.add('done');
                    b.classList.add('done');
                    matchState.remain--;
                    if (matchState.remain <= 0) ok(18);
                } else {
                    fail('این دو به هم مربوط نیستند');
                }
            });
            return b;
        }

        left.forEach(function (x) { colL.appendChild(makeChip(x, 'L')); });
        right.forEach(function (x) { colR.appendChild(makeChip(x, 'R')); });
        grid.appendChild(colL);
        grid.appendChild(colR);
        body.appendChild(grid);
    }

    function render() {
        var ex = pack.exercises[i];
        msg.textContent = '';
        msg.className = 'fun-msg';
        if (nextBtn) nextBtn.style.display = 'none';
        promptEl.textContent = ex.prompt || '';
        body.innerHTML = '';
        updateHud();
        if (ex.type === 'type') renderType(ex);
        else if (ex.type === 'match') renderMatch(ex);
        else renderMc(ex);
    }

    updateHud();
    render();
})();
