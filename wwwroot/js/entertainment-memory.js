(function () {
    'use strict';
    var brands = ['پژو', 'دنا', 'تیبا', 'سمند', 'تارا', 'شاهین', 'کوییک', 'هایما', 'جک', 'رانا', 'ریو', 'اطلس'];
    var grid = document.getElementById('memGrid');
    var msg = document.getElementById('memMsg');
    var stats = document.getElementById('memStats');
    var restart = document.getElementById('memRestart');
    if (!grid) return;

    var cards = [], first = null, lock = false, matches = 0, moves = 0, scored = false;

    function shuffle(a) {
        for (var i = a.length - 1; i > 0; i--) {
            var j = Math.floor(Math.random() * (i + 1));
            var t = a[i]; a[i] = a[j]; a[j] = t;
        }
        return a;
    }

    function start() {
        var pick = shuffle(brands.slice()).slice(0, 6);
        var deck = shuffle(pick.concat(pick));
        cards = [];
        first = null;
        lock = false;
        matches = 0;
        moves = 0;
        scored = false;
        grid.innerHTML = '';
        msg.textContent = '';
        msg.className = 'fun-msg';
        updateStats();
        deck.forEach(function (label, idx) {
            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'fun-mem-card';
            btn.dataset.value = label;
            btn.dataset.index = String(idx);
            btn.innerHTML = '<span class="fun-mem-back">?</span><span class="fun-mem-face" hidden>' + label + '</span>';
            btn.addEventListener('click', onFlip);
            grid.appendChild(btn);
            cards.push(btn);
        });
    }

    function updateStats() {
        if (stats) stats.textContent = 'حرکت: ' + moves + ' · جفت: ' + matches + '/۶';
    }

    function flipOpen(btn, open) {
        var back = btn.querySelector('.fun-mem-back');
        var face = btn.querySelector('.fun-mem-face');
        if (open) {
            btn.classList.add('open');
            if (back) back.hidden = true;
            if (face) face.hidden = false;
        } else {
            btn.classList.remove('open');
            if (back) back.hidden = false;
            if (face) face.hidden = true;
        }
    }

    function onFlip() {
        if (lock || this.classList.contains('matched') || this.classList.contains('open')) return;
        flipOpen(this, true);
        if (!first) {
            first = this;
            return;
        }
        moves++;
        updateStats();
        var a = first, b = this;
        if (a.dataset.value === b.dataset.value) {
            a.classList.add('matched');
            b.classList.add('matched');
            first = null;
            matches++;
            updateStats();
            if (matches >= 6 && !scored) {
                scored = true;
                var bonus = moves <= 10 ? 60 : moves <= 16 ? 40 : 25;
                msg.textContent = 'آفرین! همه جفت‌ها پیدا شد (+' + bonus + ' امتیاز)';
                msg.className = 'fun-msg ok';
                if (window.funSubmitScore) window.funSubmitScore('memory', bonus);
            }
        } else {
            lock = true;
            setTimeout(function () {
                flipOpen(a, false);
                flipOpen(b, false);
                first = null;
                lock = false;
            }, 650);
        }
    }

    if (restart) restart.addEventListener('click', start);
    start();
})();
