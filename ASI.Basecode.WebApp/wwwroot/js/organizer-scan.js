/* AttendX: organizer scanner page.
   Reads a student's individual pass QR with the camera (jsQR) or from a typed code, then asks the
   server to verify the registration and record attendance. The server is the only authority; this
   script just reports the outcome. */
(function () {
    'use strict';

    var form = document.getElementById('pass-scan-form');
    if (!form) { return; }

    var eventId = form.getAttribute('data-event-id');
    var ready = form.getAttribute('data-ready') === 'true';
    var token = (form.querySelector('input[name="__RequestVerificationToken"]') || {}).value || '';
    var checkInUrl = form.getAttribute('action');

    var box = document.getElementById('camera-box');
    var video = document.getElementById('camera-video');
    var canvas = document.getElementById('camera-canvas');
    var startButton = document.getElementById('camera-start');
    var stopButton = document.getElementById('camera-stop');
    var cameraSelect = document.getElementById('camera-select');
    var soundCheckbox = document.getElementById('scan-sound');
    var status = document.getElementById('scan-status');
    var statusText = document.getElementById('scan-status-text');
    var manualInput = document.getElementById('manual-code');
    var manualSubmit = document.getElementById('manual-submit');

    var resultBox = document.getElementById('scan-result');
    var resultEmpty = document.getElementById('result-empty');
    var resultBadge = document.getElementById('result-badge');
    var resultName = document.getElementById('result-name');
    var resultNumber = document.getElementById('result-number');
    var resultProgram = document.getElementById('result-program');
    var resultRegistration = document.getElementById('result-registration');
    var resultAttendance = document.getElementById('result-attendance');
    var resultTime = document.getElementById('result-time');
    var resultMessage = document.getElementById('result-message');
    var scanNext = document.getElementById('scan-next');

    var stream = null;
    var scanning = false;
    var busy = false;
    var lastCode = '';
    var lastCodeAt = 0;
    var resumeTimer = null;

    var codeLabels = {
        AlreadyCheckedIn: 'Already checked in',
        InvalidPass: 'Unknown pass',
        WrongEvent: 'Wrong event',
        NotConfirmed: 'Not confirmed',
        NotStarted: 'Check-in not open',
        Ended: 'Event closed',
        EventNotFound: 'Event not found',
        InvalidCode: 'Invalid code',
        Error: 'Error'
    };

    function showStatus(kind, message) {
        status.className = 'sx-notice sx-notice-' + kind;
        statusText.textContent = message;
    }

    function setLive(live) {
        box.classList.toggle('is-live', live);
        video.hidden = !live;
        startButton.disabled = live || !ready;
        stopButton.disabled = !live;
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
        if (!ready) { return; }
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            showStatus('warning', 'This browser cannot open the camera here. Open the page over HTTPS or localhost, or type the pass code instead.');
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
            showStatus('mint', 'Point the camera at the student pass QR.');
            fillCameraList();
            window.requestAnimationFrame(tick);
        }).catch(function (error) {
            stopCamera();
            var denied = error && (error.name === 'NotAllowedError' || error.name === 'SecurityError');
            showStatus('warning', denied
                ? 'Camera access was blocked. Allow it in your browser settings, or type the pass code instead.'
                : 'We could not start the camera. Check that no other app is using it, or type the pass code instead.');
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
                // The same pass stays in front of the camera: only submit it again after a pause.
                if (result.data !== lastCode || now - lastCodeAt > 4000) {
                    lastCode = result.data;
                    lastCodeAt = now;
                    submit(result.data);
                }
            }
        }
        window.requestAnimationFrame(tick);
    }

    function beep(ok) {
        if (!soundCheckbox || !soundCheckbox.checked) { return; }
        try {
            var AudioContext = window.AudioContext || window.webkitAudioContext;
            if (!AudioContext) { return; }
            var context = new AudioContext();
            var oscillator = context.createOscillator();
            var gain = context.createGain();
            oscillator.type = 'sine';
            oscillator.frequency.value = ok ? 880 : 220;
            gain.gain.setValueAtTime(0.08, context.currentTime);
            oscillator.connect(gain);
            gain.connect(context.destination);
            oscillator.start();
            oscillator.stop(context.currentTime + 0.15);
            oscillator.onended = function () { context.close(); };
        } catch (ignored) { /* audio is optional */ }
    }

    function renderResult(data, success) {
        resultEmpty.hidden = true;
        resultBox.hidden = false;
        scanNext.hidden = false;

        resultBadge.className = 'sx-pill ' + (success ? 'sx-pill-success' : 'sx-pill-warning');
        resultBadge.textContent = success
            ? (data.attendanceStatus || data.code || 'Checked in')
            : (data.attendanceStatus || codeLabels[data.code] || 'Not checked in');

        resultName.textContent = data.studentName || 'Student not identified';
        resultNumber.textContent = data.studentNumber || '';
        resultProgram.textContent = data.program || '';
        resultRegistration.textContent = data.registrationStatus || '—';
        resultAttendance.textContent = data.attendanceStatus || '—';
        resultTime.textContent = data.time || '—';
        resultMessage.textContent = data.message || '';
    }

    function clearResult() {
        resultBox.hidden = true;
        scanNext.hidden = true;
        resultEmpty.hidden = false;
        resultBadge.textContent = '';
        resultName.textContent = '';
        resultNumber.textContent = '';
        resultProgram.textContent = '';
        resultRegistration.textContent = '—';
        resultAttendance.textContent = '—';
        resultTime.textContent = '—';
        resultMessage.textContent = '';
    }

    function scheduleResume(success) {
        if (resumeTimer) { window.clearTimeout(resumeTimer); }
        resumeTimer = window.setTimeout(function () {
            busy = false;
            lastCodeAt = Date.now();
            if (ready) {
                showStatus('mint', 'Ready for the next pass.');
            }
        }, success ? 3500 : 5000);
    }

    function submit(code) {
        if (busy || !ready) { return; }
        busy = true;
        showStatus('mint', 'Checking the pass...');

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
            renderResult(data, !!data.success);
            beep(!!data.success);
            if (data.success) {
                showStatus('success', data.message + (data.time ? ' (' + data.time + ')' : ''));
                manualInput.value = '';
            } else if (data.code === 'AlreadyCheckedIn') {
                showStatus('warning', data.message);
            } else {
                showStatus('warning', data.message);
            }
            scheduleResume(!!data.success);
        }).catch(function () {
            showStatus('warning', 'We could not reach the server. Check your connection and try again.');
            busy = false;
        });
    }

    startButton.addEventListener('click', startCamera);
    stopButton.addEventListener('click', function () {
        stopCamera();
        showStatus('mint', 'Camera stopped. Start it again to keep scanning.');
    });
    cameraSelect.addEventListener('change', function () { if (stream) { startCamera(); } });

    scanNext.addEventListener('click', function () {
        clearResult();
        if (resumeTimer) { window.clearTimeout(resumeTimer); }
        busy = false;
        if (ready) { showStatus('mint', 'Ready for the next pass.'); }
        if (manualInput) { manualInput.focus(); }
    });

    form.addEventListener('submit', function (event) {
        event.preventDefault();
        var code = (manualInput.value || '').trim();
        if (!code) {
            showStatus('warning', 'Type the student pass code first.');
            manualInput.focus();
            return;
        }
        submit(code);
    });

    window.addEventListener('pagehide', stopCamera);
    setLive(false);
})();
