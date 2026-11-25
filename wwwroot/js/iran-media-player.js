(function () {
    'use strict';

    var player = document.getElementById('mediaPlayer');
    var nowEl = document.getElementById('nowName');
    var statusEl = document.getElementById('playStatus');
    var openBtn = document.getElementById('openTelewebion');
    var mediaEmbed = document.getElementById('mediaEmbed');
    var isRadio = document.body.getAttribute('data-media-radio') === 'true';
    if (!player) return;

    var hls = null;
    var playWatchdog = null;
    var fragLoaded = false;

    function setStatus(msg) {
        if (statusEl) statusEl.textContent = msg || '';
    }

    function clearWatchdog() {
        if (playWatchdog) {
            clearTimeout(playWatchdog);
            playWatchdog = null;
        }
    }

    function hideEmbed() {
        if (mediaEmbed) {
            mediaEmbed.style.display = 'none';
            mediaEmbed.removeAttribute('src');
        }
        if (player) player.style.display = '';
    }

    function showEmbed(url, label) {
        if (!mediaEmbed) return;
        player.style.display = 'none';
        mediaEmbed.style.display = 'block';
        mediaEmbed.src = url;
        setStatus(label || 'پخش از طریق تلوبیون در همین صفحه');
    }

    function stopCurrent() {
        clearWatchdog();
        fragLoaded = false;
        if (hls) {
            hls.destroy();
            hls = null;
        }
        hideEmbed();
        player.removeAttribute('src');
        player.load();
    }

    function buildProxyUrl(slug) {
        return '/Entertainment/Manifest?slug=' + encodeURIComponent(slug) +
            '&radio=' + (isRadio ? 'true' : 'false');
    }

    function filterSources(streamUrls) {
        var list = [];
        var pageHttps = window.location.protocol === 'https:';
        if (streamUrls && streamUrls.length) {
            streamUrls.forEach(function (u) {
                if (pageHttps && u.indexOf('http://') === 0) return;
                list.push(u);
            });
        }
        return list;
    }

    function startWatchdog(onFail) {
        clearWatchdog();
        playWatchdog = setTimeout(function () {
            if (!fragLoaded && player.readyState < 2) {
                onFail();
            }
        }, 9000);
    }

    function playWithHls(url, onFail) {
        if (!window.Hls || !Hls.isSupported()) {
            if (player.canPlayType('application/vnd.apple.mpegurl')) {
                player.src = url;
                player.play().catch(function () { });
                startWatchdog(onFail);
                return true;
            }
            return false;
        }

        hls = new Hls({
            enableWorker: true,
            lowLatencyMode: false,
            maxLiveSyncPlaybackRate: 1.5,
            xhrSetup: function (xhr) {
                xhr.withCredentials = false;
            }
        });

        hls.loadSource(url);
        hls.attachMedia(player);

        hls.on(Hls.Events.MANIFEST_PARSED, function () {
            setStatus('در حال بارگذاری صدا/تصویر…');
            player.play().catch(function () {
                setStatus('روی ▶ پخش بزنید');
            });
            startWatchdog(onFail);
        });

        hls.on(Hls.Events.FRAG_LOADED, function () {
            fragLoaded = true;
            clearWatchdog();
            setStatus('در حال پخش');
        });

        hls.on(Hls.Events.ERROR, function (_, data) {
            if (data.fatal) {
                if (hls) {
                    hls.destroy();
                    hls = null;
                }
                onFail();
            }
        });

        player.onerror = function () { onFail(); };

        return true;
    }

    function tryHlsSources(slug, name, webUrl, sources, index, onAllFailed) {
        if (index >= sources.length) {
            onAllFailed();
            return;
        }

        var url = sources[index];
        setStatus('منبع ' + (index + 1) + ' از ' + sources.length + '…');
        stopCurrent();
        hideEmbed();

        var played = playWithHls(url, function () {
            tryHlsSources(slug, name, webUrl, sources, index + 1, onAllFailed);
        });

        if (!played) {
            tryHlsSources(slug, name, webUrl, sources, index + 1, onAllFailed);
        }
    }

    function playChannel(slug, name, webUrl, streamUrls) {
        document.querySelectorAll('.channel-btn').forEach(function (btn) {
            btn.classList.toggle('active', btn.getAttribute('data-slug') === slug);
        });

        nowEl.innerHTML = name + ' · <a href="' + webUrl + '" target="_blank" rel="noopener">تلوبیون</a>';
        if (openBtn) {
            openBtn.href = webUrl;
            openBtn.style.display = 'inline-flex';
        }

        stopCurrent();

        if (!isRadio && mediaEmbed) {
            showEmbed(webUrl, 'پخش زنده از تلوبیون — اگر تصویر نیامد VPN را خاموش کنید');
            return;
        }

        var sources = filterSources(streamUrls);
        sources.push(buildProxyUrl(slug));

        tryHlsSources(slug, name, webUrl, sources, 0, function () {
            if (mediaEmbed) {
                showEmbed(webUrl, 'پخش از تلوبیون — پخش مستقیم در سایت ناموفق بود');
            } else {
                setStatus('پخش ناموفق — دکمه «صدا و سیما» یا تلوبیون را بزنید.');
            }
        });
    }

    document.querySelectorAll('.channel-btn').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var streams = [];
            try {
                streams = JSON.parse(btn.getAttribute('data-streams') || '[]');
            } catch (e) { /* ignore */ }

            playChannel(
                btn.getAttribute('data-slug'),
                btn.getAttribute('data-name'),
                btn.getAttribute('data-web'),
                streams
            );
        });
    });

    var first = document.querySelector('.channel-btn');
    if (first) {
        var firstStreams = [];
        try {
            firstStreams = JSON.parse(first.getAttribute('data-streams') || '[]');
        } catch (e) { /* ignore */ }

        playChannel(
            first.getAttribute('data-slug'),
            first.getAttribute('data-name'),
            first.getAttribute('data-web'),
            firstStreams
        );
    }
})();
