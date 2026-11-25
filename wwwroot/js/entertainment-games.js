(function () {
    'use strict';

    var WORDS = [
        'پژو', 'تیبا', 'دنا', 'سمند', 'رانا', 'کوییک', 'پاسات', 'پراید', 'شاهین',
        'اطلس', 'تارا', 'هایما', 'جک', 'ریو', 'آریو', 'وانت', 'بنز'
    ];

    var persianLetters = 'ابپتثجچحخدذرزژسشصضطظعغفقکگلمنوهی';
    var secret = '';
    var wordLen = 0;
    var maxRows = 6;
    var currentRow = 0;
    var gameOver = false;
    var keyStates = {};

    function norm(s) {
        return (s || '').replace(/ي/g, 'ی').replace(/ك/g, 'ک').trim();
    }

    function initAmirza() {
        secret = norm(WORDS[Math.floor(Math.random() * WORDS.length)]);
        wordLen = secret.length;
        currentRow = 0;
        gameOver = false;
        keyStates = {};

        var hint = document.getElementById('amirzaHint');
        if (hint) hint.textContent = 'کلمه ' + wordLen + ' حرفی · سبز = جای درست · زرد = حرف هست · خاکستری = نیست';

        var input = document.getElementById('amirzaInput');
        if (input) {
            input.value = '';
            input.maxLength = wordLen;
            input.placeholder = wordLen + ' حرف — نام خودرو';
            input.disabled = false;
        }
        var submit = document.getElementById('amirzaSubmit');
        if (submit) submit.disabled = false;

        setMsg('حدس بزن!', '');
        buildBoard();
        buildKeyboard();
    }

    function setMsg(text, type) {
        var el = document.getElementById('amirzaMsg');
        if (!el) return;
        el.textContent = text;
        el.className = 'amirza-msg' + (type ? ' ' + type : '');
    }

    function buildBoard() {
        var board = document.getElementById('amirzaBoard');
        if (!board) return;
        board.innerHTML = '';
        for (var r = 0; r < maxRows; r++) {
            var row = document.createElement('div');
            row.className = 'amirza-row';
            row.dataset.row = r;
            for (var c = 0; c < wordLen; c++) {
                var tile = document.createElement('div');
                tile.className = 'amirza-tile';
                tile.dataset.col = c;
                row.appendChild(tile);
            }
            board.appendChild(row);
        }
    }

    function buildKeyboard() {
        var box = document.getElementById('amirzaKeyboard');
        if (!box) return;
        box.innerHTML = '';
        persianLetters.split('').forEach(function (ch) {
            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'amirza-key';
            btn.textContent = ch;
            btn.dataset.ch = ch;
            btn.addEventListener('click', function () {
                if (gameOver) return;
                var input = document.getElementById('amirzaInput');
                if (input && input.value.length < wordLen) {
                    input.value += ch;
                }
            });
            box.appendChild(btn);
        });
    }

    function updateKeyboard(letter, state) {
        var prev = keyStates[letter];
        var rank = { absent: 1, present: 2, correct: 3 };
        if (prev && rank[prev] >= rank[state]) return;
        keyStates[letter] = state;
        document.querySelectorAll('.amirza-key').forEach(function (btn) {
            if (btn.dataset.ch === letter) {
                btn.classList.remove('correct', 'present', 'absent');
                btn.classList.add(state);
                btn.disabled = state === 'absent' || state === 'correct';
            }
        });
    }

    function evaluate(guess) {
        var result = [];
        var secretArr = secret.split('');
        var used = secretArr.map(function () { return false; });

        for (var i = 0; i < wordLen; i++) {
            if (guess[i] === secretArr[i]) {
                result[i] = 'correct';
                used[i] = true;
            }
        }
        for (var j = 0; j < wordLen; j++) {
            if (result[j]) continue;
            var found = -1;
            for (var k = 0; k < wordLen; k++) {
                if (!used[k] && secretArr[k] === guess[j]) {
                    found = k;
                    break;
                }
            }
            if (found >= 0) {
                result[j] = 'present';
                used[found] = true;
            } else {
                result[j] = 'absent';
            }
        }
        return result;
    }

    function showRow(guess, states) {
        var row = document.querySelector('.amirza-row[data-row="' + currentRow + '"]');
        if (!row) return;
        for (var i = 0; i < wordLen; i++) {
            var tile = row.children[i];
            tile.textContent = guess[i];
            tile.classList.add('filled', states[i]);
            updateKeyboard(guess[i], states[i]);
        }
        currentRow++;
    }

    function submitGuess() {
        if (gameOver) return;
        var input = document.getElementById('amirzaInput');
        var guess = norm(input ? input.value : '');
        if (guess.length !== wordLen) {
            setMsg('باید ' + wordLen + ' حرف بنویسید', '');
            return;
        }
        if (!guess.split('').every(function (c) { return persianLetters.indexOf(c) >= 0; })) {
            setMsg('فقط حروف فارسی', '');
            return;
        }

        var states = evaluate(guess);
        showRow(guess, states);
        if (input) input.value = '';

        if (guess === secret) {
            gameOver = true;
            setMsg('آفرین! درست بود — ' + secret + ' 🎉 +۵۰ امتیاز', 'win');
            if (window.funSubmitScore) window.funSubmitScore('amirza', 50);
            if (input) input.disabled = true;
            document.getElementById('amirzaSubmit').disabled = true;
        } else if (currentRow >= maxRows) {
            gameOver = true;
            setMsg('تمام شد! جواب: ' + secret, 'lose');
            if (input) input.disabled = true;
            document.getElementById('amirzaSubmit').disabled = true;
        } else {
            setMsg('تلاش ' + currentRow + ' از ' + maxRows, '');
        }
    }

    var quizzes = [
        { q: 'کدام خودرو معمولاً زودتر فروش می‌رود؟', opts: ['پرفروش و معروف', 'رنگ نامناسب', 'قیمت نامشخص'], ans: 0 },
        { q: 'اگر خودرو زیاد در پارکینگ بماند؟', opts: ['پیگیری مشتری', 'هیچ کاری نکن', 'پنهان کردن'], ans: 0 },
        { q: '۲ + ۲ × ۳ چند می‌شود؟', opts: ['۸', '۱۲', '۶'], ans: 0 }
    ];

    function initQuiz() {
        var q = quizzes[Math.floor(Math.random() * quizzes.length)];
        document.getElementById('quizQ').textContent = q.q;
        document.getElementById('quizResult').textContent = '';
        var box = document.getElementById('quizOpts');
        box.innerHTML = '';
        q.opts.forEach(function (opt, i) {
            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'btn btn-outline-secondary btn-sm quiz-opt';
            btn.textContent = opt;
            btn.addEventListener('click', function () {
                document.getElementById('quizResult').textContent =
                    i === q.ans ? 'درست ✓' : 'اشتباه — ' + q.opts[q.ans];
                document.getElementById('quizResult').style.color = i === q.ans ? '#047857' : '#b91c1c';
            });
            box.appendChild(btn);
        });
    }

    var submitBtn = document.getElementById('amirzaSubmit');
    if (submitBtn) submitBtn.addEventListener('click', submitGuess);
    var inputEl = document.getElementById('amirzaInput');
    if (inputEl) inputEl.addEventListener('keydown', function (e) {
        if (e.key === 'Enter') submitGuess();
    });
    var newBtn = document.getElementById('amirzaNew');
    if (newBtn) newBtn.addEventListener('click', initAmirza);
    var quizNew = document.getElementById('quizNew');
    if (quizNew) quizNew.addEventListener('click', initQuiz);

    initAmirza();
    initQuiz();
})();
