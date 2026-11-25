(function () {
    'use strict';
    document.querySelectorAll('[data-reveal]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var card = btn.closest('.fun-riddle-card');
            var ans = card?.querySelector('.fun-riddle-a');
            if (ans) {
                ans.hidden = false;
                btn.textContent = 'جواب';
                btn.disabled = true;
                btn.classList.add('revealed');
            }
        });
    });
})();
