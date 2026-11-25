(function () {
    'use strict';

    function fmt(n) { return Math.round(n).toLocaleString('fa-IR'); }

    function calc1() {
        var price = parseFloat(document.getElementById('c1Price').value) || 0;
        var down = parseFloat(document.getElementById('c1Down').value) || 0;
        var months = parseInt(document.getElementById('c1Months').value, 10) || 1;
        var rate = parseFloat(document.getElementById('c1Rate').value) || 0;
        var loan = Math.max(0, price - down) * 1e6;
        var mr = rate / 100 / 12;
        var pay = mr <= 0 ? loan / months : loan * (mr * Math.pow(1 + mr, months)) / (Math.pow(1 + mr, months) - 1);
        document.getElementById('c1Out').textContent = 'قسط: ' + fmt(pay) + ' تومان/ماه';
    }

    function calc2() {
        var buy = (parseFloat(document.getElementById('c2Buy').value) || 0) * 1e6;
        var sell = (parseFloat(document.getElementById('c2Sell').value) || 0) * 1e6;
        var cost = (parseFloat(document.getElementById('c2Cost').value) || 0) * 1e6;
        var profit = sell - buy - cost;
        document.getElementById('c2Out').textContent = 'سود خالص: ' + fmt(profit) + ' تومان';
    }

    function calc3() {
        var fuel = (parseFloat(document.getElementById('c3Fuel').value) || 0) * 1e6;
        var ins = (parseFloat(document.getElementById('c3Ins').value) || 0) * 1e6 / 12;
        var svc = (parseFloat(document.getElementById('c3Svc').value) || 0) * 1e6 / 12;
        document.getElementById('c3Out').textContent = '≈ ' + fmt(fuel + ins + svc) + ' تومان/ماه';
    }

    ['c1Price','c1Down','c1Months','c1Rate'].forEach(function (id) {
        document.getElementById(id)?.addEventListener('input', calc1);
    });
    ['c2Buy','c2Sell','c2Cost'].forEach(function (id) {
        document.getElementById(id)?.addEventListener('input', calc2);
    });
    ['c3Fuel','c3Ins','c3Svc'].forEach(function (id) {
        document.getElementById(id)?.addEventListener('input', calc3);
    });
    calc1(); calc2(); calc3();
})();
