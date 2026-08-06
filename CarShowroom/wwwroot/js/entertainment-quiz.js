(function () {
    'use strict';
    var round = [];
    var idx = 0;
    var correct = 0;
    var answered = false;

    function shuffle(arr) {
        var a = arr.slice();
        for (var i = a.length - 1; i > 0; i--) {
            var j = Math.floor(Math.random() * (i + 1));
            var t = a[i]; a[i] = a[j]; a[j] = t;
        }
        return a;
    }

    function startRound() {
        round = shuffle(window.QUIZ_BANK || []).slice(0, 5);
        idx = 0;
        correct = 0;
        showQuestion();
    }

    function showQuestion() {
        answered = false;
        document.getElementById('quizNext').style.display = 'none';
        document.getElementById('quizMsg').textContent = '';
        if (idx >= round.length) {
            var pts = correct * 15;
            document.getElementById('quizQ').textContent = 'پایان! ' + correct + ' از ۵ درست';
            document.getElementById('quizOpts').innerHTML = '';
            document.getElementById('quizProgress').textContent = '';
            if (window.funSubmitScore) window.funSubmitScore('quiz', pts);
            return;
        }
        var q = round[idx];
        document.getElementById('quizProgress').textContent = 'سوال ' + (idx + 1) + ' از ۵';
        document.getElementById('quizQ').textContent = q.question;
        var box = document.getElementById('quizOpts');
        box.innerHTML = '';
        q.options.forEach(function (opt, i) {
            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'btn btn-outline-secondary btn-sm d-block w-100 mb-2 text-start';
            btn.textContent = opt;
            btn.addEventListener('click', function () {
                if (answered) return;
                answered = true;
                if (i === q.correctIndex) {
                    correct++;
                    document.getElementById('quizMsg').textContent = 'درست ✓';
                    document.getElementById('quizMsg').className = 'fun-msg ok mt-2';
                } else {
                    document.getElementById('quizMsg').textContent = 'اشتباه — ' + q.options[q.correctIndex];
                    document.getElementById('quizMsg').className = 'fun-msg err mt-2';
                }
                document.getElementById('quizNext').style.display = 'inline-block';
            });
            box.appendChild(btn);
        });
    }

    document.getElementById('quizNext')?.addEventListener('click', function () {
        idx++;
        showQuestion();
    });

    startRound();
})();
