/* AttendX: Scan event QR page.
   Reads the shared event QR with the camera (jsQR) or from a typed code, then asks the server to
   record attendance. The server decides whether the check-in is valid; this script only reports it. */
(function () {
    'use strict';

    var form = document.getElementById('checkin-form');
    if (!form) { return; }

    var eventId = form.getAttribute('data-event-id');
    var token = (form.querySelector('input[name="__RequestVerificationToken"]') || {}).value || '';
    var checkInUrl = form.getAttribute('action');

    var box = document.getElementById('camera-box');
    var video = document.getElementById('camera-video');
    var canvas = document.getElementById('camera-canvas');
    var startButton = document.getElementById('camera-start');
    var stopButton = document.getElementById('camera-stop');
    var cameraSelect = document.getElementById('camera-select');
    var status = document.getElementById('scan-status');
    var statusText = document.getElementById('scan-status-text');
    var manualInput = document.getElementById('manual-code');
    var manualSubmit = document.getElementById('manual-submit');

    var stream = null;
    var scanning = false;
    var busy = false;
    var lastCode = '';
    var lastCodeAt = 0;

    function showStatus(kind, message) {
        status.className = 'sx-notice sx-notice-' + kind;
        statusText.textContent = message;
    }

    function setLive(live) {
        box.classList.toggle('is-live', live);
        video.hidden = !live;
        startButton.disabled = live || form.getAttribute('data-ready') !== 'true';
        stopButton.disabled = !live;
    }

    function lockPage() {
        form.setAttribute('data-ready', 'false');
        stopCamera();
        startButton.disabled = true;
        manualInput.disabled = true;
        manualSubmit.disabled = true;
    }

    function stopCamera() {
        scanning = false;
        if (stream) {
            stream.getTracks().forEach(function (track) { track.stop(); });
            stream = null;
        }
        video.srcObject = null;
        setLive(false);
    }

    function fillCameraList() {
        if (!navigator.mediaDevices || !navigator.mediaDevices.enumerateDevices) { return; }
        navigator.mediaDevices.enumerateDevices().then(function (devices) {
            var cams = devices.filter(function (d) { return d.kind === 'videoinput'; });
            var current = cameraSelect.value;
            cameraSelect.innerHTML = '';
            var first = document.createElement('option');
            first.value = '';
            first.textContent = 'Default camera';
            cameraSelect.appendChild(first);
            cams.forEach(function (cam, index) {
                var option = document.createElement('option');
                option.value = cam.deviceId;
                option.textContent = cam.label || ('Camera ' + (index + 1));
                cameraSelect.appendChild(option);
            });
            cameraSelect.value = current;
        }).catch(function () { /* the default camera still works */ });
    }

    function startCamera() {
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            showStatus('warning', 'This browser cannot open the camera here. Open the page over HTTPS or localhost, or type the event code instead.');
            return;
        }
        stopCamera();
        var constraints = { video: cameraSelect.value ? { deviceId: { exact: cameraSelect.value } } : { facingMode: 'environment' }, audio: false };
        navigator.mediaDevices.getUserMedia(constraints).then(function (media) {
            stream = media;
            video.srcObject = media;
            return video.play();
        }).then(function () {
            setLive(true);
            scanning = true;
            showStatus('mint', 'Point the camera at the event QR code.');
            fillCameraList();
            window.requestAnimationFrame(tick);
        }).catch(function (error) {
            stopCamera();
            var denied = error && (error.name === 'NotAllowedError' || error.name === 'SecurityError');
            showStatus('warning', denied
                ? 'Camera access was blocked. Allow it in your browser settings, or type the event code instead.'
                : 'We could not start the camera. Check that no other app is using it, or type the event code instead.');
        });
    }

    function tick() {
        if (!scanning) { return; }
        if (video.readyState === video.HAVE_ENOUGH_DATA && !busy && typeof jsQR === 'function') {
            var width = Math.min(video.videoWidth, 640);
            var height = Math.round(video.videoHeight * (width / video.videoWidth));
            canvas.width = width;
            canvas.height = height;
            var context = canvas.getContext('2d', { willReadFrequently: true });
            context.drawImage(video, 0, 0, width, height);
            var image = context.getImageData(0, 0, width, height);
            var result = jsQR(image.data, width, height, { inversionAttempts: 'dontInvert' });
            if (result && result.data) {
                var now = Date.now();
                // The same wrong code stays in front of the camera: only report it every few seconds.
                if (result.data !== lastCode || now - lastCodeAt > 4000) {
                    lastCode = result.data;
                    lastCodeAt = now;
                    submit(result.data);
                }
            }
        }
        window.requestAnimationFrame(tick);
    }

    // Outcomes after which scanning again would not help.
    var finished = { AlreadyCheckedIn: 1, NotRegistered: 1, Ended: 1, NotStarted: 1, NoCode: 1, Present: 1, Late: 1 };

    function submit(code) {
        if (busy) { return; }
        busy = true;
        showStatus('mint', 'Checking your code...');

        var body = new URLSearchParams();
        body.append('eventId', eventId);
        body.append('code', code);
        body.append('__RequestVerificationToken', token);

        fetch(checkInUrl, {
            method: 'POST',
            credentials: 'same-origin',
            headers: { 'X-Requested-With': 'XMLHttpRequest', 'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8' },
            body: body.toString()
        }).then(function (response) {
            if (!response.ok) { throw new Error('http ' + response.status); }
            return response.json();
        }).then(function (data) {
            if (data.success) {
                showStatus('success', data.message + (data.time ? ' (' + data.time + ')' : ''));
                lockPage();
            } else if (data.code === 'AlreadyCheckedIn') {
                showStatus('success', data.message);
                lockPage();
            } else {
                showStatus('warning', data.message);
                if (finished[data.code]) { lockPage(); }
            }
        }).catch(function () {
            showStatus('warning', 'We could not reach the server. Check your connection and try again.');
        }).then(function () {
            busy = false;
        });
    }

    startButton.addEventListener('click', startCamera);
    stopButton.addEventListener('click', function () {
        stopCamera();
        showStatus('mint', 'Camera stopped. Start it again to keep scanning.');
    });
    cameraSelect.addEventListener('change', function () { if (stream) { startCamera(); } });

    form.addEventListener('submit', function (event) {
        event.preventDefault();
        var code = (manualInput.value || '').trim();
        if (!code) {
            showStatus('warning', 'Type the event code first.');
            manualInput.focus();
            return;
        }
        submit(code);
    });

    window.addEventListener('pagehide', stopCamera);
    setLive(false);
})();
