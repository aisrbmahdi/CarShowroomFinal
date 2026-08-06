(function () {
    'use strict';
    var cur = null;
    var sil = document.getElementById('sil');
    var info = document.getElementById('carInfo');
    var msg = document.getElementById('msg');

    function pick() {
        if (!window.CHALLENGES || !CHALLENGES.length) return;
        cur = CHALLENGES[Math.floor(Math.random() * CHALLENGES.length)];
        if (sil) {
            sil.style.background = 'linear-gradient(135deg,' + cur.silhouetteHue + ',#0f172a)';
            sil.classList.remove('revealed');
            sil.textContent = '🚗';
        }
        if (info) info.textContent = cur.year + ' · ' + cur.color + ' · ' + cur.hint;
        if (msg) msg.textContent = 'نام خودرو را در ذهن داری؟ قیمت بزن!';
        var inp = document.getElementById('guessPrice');
        if (inp) inp.value = '';
    }

    function scorePoints(pct) {
        if (pct <= 5) return 100;
        if (pct <= 10) return 80;
        if (pct <= 15) return 50;
        return 10;
    }

    document.getElementById('btnGuess')?.addEventListener('click', function () {
        if (!cur) return;
        var guess = parseFloat(document.getElementById('guessPrice').value);
        if (!guess || guess <= 0) return;
        var diff = Math.abs(guess - cur.priceMillion);
        var pct = (diff / cur.priceMillion) * 100;
        var pts = scorePoints(pct);
        if (sil) {
            sil.classList.add('revealed');
            sil.textContent = cur.name;
        }
        msg.className = 'fun-msg ' + (pct <= 15 ? 'ok' : 'err');
        msg.textContent = cur.name + ' ≈ ' + cur.priceMillion + ' میلیون · اختلاف ' + pct.toFixed(1) + '% · +' + pts + ' امتیاز';
        if (window.funSubmitScore) window.funSubmitScore('price', pts);
    });

    document.getElementById('btnNext')?.addEventListener('click', pick);
    pick();
})();
