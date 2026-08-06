(function () {
    'use strict';
    var words = [
        { show: 'خودرو', type: 'car' },
        { show: 'موتور', type: 'engine' },
        { show: 'قیمت', type: 'price' },
        { show: 'تخفیف', type: 'discount' },
        { show: 'مشتری', type: 'customer' },
        { show: 'بیمه', type: 'insurance' },
        { show: 'قسط', type: 'installment' },
        { show: 'کارکرد', type: 'mileage' },
        { show: 'برند', type: 'brand' },
        { show: 'مدل', type: 'model' },
        { show: 'رنگ', type: 'color' },
        { show: 'سفید', type: 'white' },
        { show: 'مشکی', type: 'black' },
        { show: 'قرارداد', type: 'contract' },
        { show: 'تحویل', type: 'delivery' },
        { show: 'گارانتی', type: 'warranty' },
        { show: 'نمایشگاه', type: 'showroom' },
        { show: 'فروش', type: 'sale' }
    ];

    var prompt = document.getElementById('typePrompt');
    var input = document.getElementById('typeInput');
    var msg = document.getElementById('typeMsg');
    var timerEl = document.getElementById('typeTimer');
    var scoreEl = document.getElementById('typeScore');
    var startBtn = document.getElementById('typeStart');
    if (!prompt || !input) return;

    var idx = 0, score = 0, left = 45, timer = null, running = false, scored = false, order = [];

    function shuffle(a) {
        a = a.slice();
        for (var i = a.length - 1; i > 0; i--) {
            var j = Math.floor(Math.random() * (i + 1));
            var t = a[i]; a[i] = a[j]; a[j] = t;
        }
        return a;
    }

    function showWord() {
        if (idx >= order.length) order = shuffle(words);
        var w = order[idx];
        prompt.textContent = w.show;
        prompt.dataset.answer = w.type;
        input.value = '';
        input.focus();
    }

    function tick() {
        left--;
        if (timerEl) timerEl.textContent = left + ' ثانیه';
        if (left <= 0) endRound();
    }

    function endRound() {
        running = false;
        clearInterval(timer);
        input.disabled = true;
        if (startBtn) startBtn.disabled = false;
        var pts = Math.min(80, score * 8);
        msg.textContent = 'تمام! ' + score + ' درست — +' + pts + ' امتیاز';
        msg.className = 'fun-msg ok';
        if (!scored && pts > 0 && window.funSubmitScore) {
            scored = true;
            window.funSubmitScore('typing', pts);
        }
    }

    function start() {
        clearInterval(timer);
        score = 0;
        left = 45;
        idx = 0;
        scored = false;
        running = true;
        order = shuffle(words);
        input.disabled = false;
        if (startBtn) startBtn.disabled = true;
        if (scoreEl) scoreEl.textContent = '۰';
        if (timerEl) timerEl.textContent = '۴۵ ثانیه';
        msg.textContent = 'معادل انگلیسی را سریع تایپ کنید';
        msg.className = 'fun-msg';
        showWord();
        timer = setInterval(tick, 1000);
    }

    function check() {
        if (!running) return;
        var ans = (prompt.dataset.answer || '').toLowerCase().trim();
        var val = (input.value || '').toLowerCase().trim();
        if (val === ans) {
            score++;
            idx++;
            if (scoreEl) scoreEl.textContent = String(score);
            showWord();
        }
    }

    input.addEventListener('keydown', function (e) {
        if (e.key === 'Enter') {
            e.preventDefault();
            check();
        }
    });
    if (startBtn) startBtn.addEventListener('click', start);
})();
