(function () {
    'use strict';
    var words = ['پژو', 'دناپلاس', 'تیبا', 'سمند', 'تارا', 'شاهین', 'کوییک', 'هایما', 'رانا', 'اطلس', 'پراید', 'وانت'];
    var board = document.getElementById('scrBoard');
    var input = document.getElementById('scrInput');
    var msg = document.getElementById('scrMsg');
    var next = document.getElementById('scrNext');
    var hint = document.getElementById('scrHint');
    if (!board || !input) return;

    var answer = '', round = 0, correct = 0, scored = false;

    function shuffleStr(s) {
        var a = s.split('');
        for (var i = a.length - 1; i > 0; i--) {
            var j = Math.floor(Math.random() * (i + 1));
            var t = a[i]; a[i] = a[j]; a[j] = t;
        }
        var out = a.join('');
        return out === s ? shuffleStr(s) : out;
    }

    function pick() {
        answer = words[Math.floor(Math.random() * words.length)];
        var scrambled = shuffleStr(answer);
        board.textContent = scrambled;
        input.value = '';
        input.focus();
        msg.textContent = '';
        msg.className = 'fun-msg';
        if (hint) hint.textContent = 'حروف را مرتب کنید · دور ' + (round + 1);
    }

    function submit() {
        var val = (input.value || '').replace(/\s+/g, '');
        if (!val) return;
        if (val === answer) {
            correct++;
            round++;
            msg.textContent = 'درست بود!';
            msg.className = 'fun-msg ok';
            if (correct >= 5 && !scored) {
                scored = true;
                if (window.funSubmitScore) window.funSubmitScore('scramble', 40);
                msg.textContent = '۵ تا درست! +۴۰ امتیاز';
            }
            setTimeout(pick, 500);
        } else {
            msg.textContent = 'اشتباه — دوباره تلاش کنید';
            msg.className = 'fun-msg err';
        }
    }

    if (next) next.addEventListener('click', function () {
        round++;
        pick();
    });
    input.addEventListener('keydown', function (e) {
        if (e.key === 'Enter') {
            e.preventDefault();
            submit();
        }
    });
    document.getElementById('scrSubmit')?.addEventListener('click', submit);
    pick();
})();
