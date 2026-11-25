/* Cinematic gold-car login — parallax, dust, password toggle */
(function () {
    var world = document.getElementById('showroomWorld');
    var viewport = document.getElementById('showroomViewport');
    if (!world || !viewport) return;

    requestAnimationFrame(function () {
        world.classList.add('is-ready');
    });

    var reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    var isTouch = window.matchMedia('(hover: none), (pointer: coarse)').matches;

    if (!reduceMotion) {
        var dustHost = document.getElementById('showroomParticles');
        if (dustHost && !isTouch) {
            var count = 22;
            var frag = document.createDocumentFragment();
            for (var i = 0; i < count; i++) {
                var speck = document.createElement('span');
                speck.style.left = (6 + Math.random() * 88).toFixed(1) + '%';
                speck.style.top = (35 + Math.random() * 50).toFixed(1) + '%';
                speck.style.animationDuration = (4.5 + Math.random() * 7).toFixed(1) + 's';
                speck.style.animationDelay = (Math.random() * 7).toFixed(1) + 's';
                speck.style.width = speck.style.height = (2 + Math.random() * 3).toFixed(0) + 'px';
                frag.appendChild(speck);
            }
            dustHost.appendChild(frag);
        }
    }

    if (reduceMotion || isTouch) return;

    var pending = false;
    var lastX = 0;
    var lastY = 0;
    var baseX = 4;
    var baseY = -8;
    var stage = document.getElementById('loginStage') || viewport;

    function apply() {
        pending = false;
        var rect = viewport.getBoundingClientRect();
        if (!rect.width || !rect.height) return;
        var nx = ((lastX - rect.left) / rect.width) * 2 - 1;
        var ny = ((lastY - rect.top) / rect.height) * 2 - 1;
        world.style.setProperty('--sr-rx', (baseX + (-ny * 6)).toFixed(2) + 'deg');
        world.style.setProperty('--sr-ry', (baseY + (nx * 10)).toFixed(2) + 'deg');
    }

    stage.addEventListener('pointermove', function (e) {
        lastX = e.clientX;
        lastY = e.clientY;
        if (pending) return;
        pending = true;
        requestAnimationFrame(apply);
    }, { passive: true });

    stage.addEventListener('pointerleave', function () {
        world.style.setProperty('--sr-rx', baseX + 'deg');
        world.style.setProperty('--sr-ry', baseY + 'deg');
    });
})();

(function () {
    var toggleBtn = document.getElementById('passwordToggle');
    var passwordInput = document.getElementById('password');
    var toggleIcon = document.getElementById('toggleIcon');
    if (!toggleBtn || !passwordInput || !toggleIcon) return;

    toggleBtn.addEventListener('click', function () {
        if (passwordInput.type === 'password') {
            passwordInput.type = 'text';
            toggleIcon.classList.remove('bi-eye-slash');
            toggleIcon.classList.add('bi-eye');
        } else {
            passwordInput.type = 'password';
            toggleIcon.classList.remove('bi-eye');
            toggleIcon.classList.add('bi-eye-slash');
        }
    });
})();
