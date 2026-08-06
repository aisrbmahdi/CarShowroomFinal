(function () {
    'use strict';
    var cur = null;
    var sil = document.getElementById('sil');
    var hint = document.getElementById('hint');
    var msg = document.getElementById('msg');

    function norm(s) {
        return (s || '').replace(/\s+/g, '').replace(/ي/g, 'ی').replace(/ك/g, 'ک').toLowerCase();
    }

    function pick() {
        if (!window.GUESS_CARS || !GUESS_CARS.length) return;
        cur = GUESS_CARS[Math.floor(Math.random() * GUESS_CARS.length)];
        if (sil) {
            sil.style.background = 'linear-gradient(135deg,' + cur.silhouetteHue + ',#0f172a)';
            sil.textContent = cur.emoji;
            sil.classList.remove('revealed');
            sil.style.filter = 'blur(8px)';
        }
        if (hint) hint.textContent = 'سرنخ: ' + cur.hint + ' · برند: ' + cur.brand.substring(0, 2) + '…';
        if (msg) msg.textContent = '';
        var inp = document.getElementById('guessInput');
        if (inp) inp.value = '';
    }

    document.getElementById('btnGuess')?.addEventListener('click', function () {
        if (!cur) return;
        var guess = norm(document.getElementById('guessInput').value);
        var target = norm(cur.model);
        if (!guess) return;
        if (sil) { sil.style.filter = 'none'; sil.classList.add('revealed'); }
        if (guess.indexOf(target) >= 0 || target.indexOf(guess) >= 0) {
            msg.className = 'fun-msg ok';
            msg.textContent = 'درست! ' + cur.brand + ' ' + cur.model + ' 🎉 +۳۰ امتیاز';
            if (window.funSubmitScore) window.funSubmitScore('guess', 30);
        } else {
            msg.className = 'fun-msg err';
            msg.textContent = 'اشتباه — جواب: ' + cur.brand + ' ' + cur.model;
        }
    });

    document.getElementById('btnNext')?.addEventListener('click', pick);
    pick();
})();
