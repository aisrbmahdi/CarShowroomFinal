(function () {
    'use strict';

    function calcInstallment() {
        var price = parseFloat(document.getElementById('calcPrice')?.value) || 0;
        var down = parseFloat(document.getElementById('calcDown')?.value) || 0;
        var months = parseInt(document.getElementById('calcMonths')?.value, 10) || 1;
        var rate = parseFloat(document.getElementById('calcRate')?.value) || 0;
        var loan = Math.max(0, price - down) * 1_000_000;
        var monthlyRate = rate / 100 / 12;
        var payment;
        if (monthlyRate <= 0) payment = loan / months;
        else payment = loan * (monthlyRate * Math.pow(1 + monthlyRate, months)) / (Math.pow(1 + monthlyRate, months) - 1);
        var el = document.getElementById('calcResult');
        if (el) el.textContent = 'قسط ماهانه: ' + Math.round(payment).toLocaleString('fa-IR') + ' تومان';
    }

    ['calcPrice', 'calcDown', 'calcMonths', 'calcRate'].forEach(function (id) {
        var el = document.getElementById(id);
        if (el) el.addEventListener('input', calcInstallment);
    });
    calcInstallment();

    window.funSubmitScore = function (game, points) {
        var form = document.getElementById('funScoreForm');
        if (!form) return;
        var token = form.querySelector('input[name="__RequestVerificationToken"]');
        if (!token) return;
        fetch('/Entertainment/SubmitScore', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded',
                'RequestVerificationToken': token.value
            },
            body: 'game=' + encodeURIComponent(game) + '&points=' + encodeURIComponent(points) + '&__RequestVerificationToken=' + encodeURIComponent(token.value)
        }).catch(function () { });
    };
})();
