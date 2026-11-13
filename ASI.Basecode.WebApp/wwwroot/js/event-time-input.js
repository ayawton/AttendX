// ==========================================================================
// AttendX - Organizer event time input (event-time-input.js)
// A date picker plus a typed time (h:mm) and an AM / PM select. The hidden
// input keeps the combined value (yyyy-MM-ddTHH:mm) that the server expects.
// ==========================================================================
(function () {
    // Accepts 9, 930, 9:30, 9:30pm, 9:30 PM, 09:30
    var TIME_PATTERN = /^(\d{1,2})(?::?(\d{2}))?\s*([ap])?m?$/i;

    function pad(n) { return (n < 10 ? '0' : '') + n; }

    function parseTime(text) {
        var m = TIME_PATTERN.exec((text || '').trim());
        if (!m) return null;
        var hour = parseInt(m[1], 10);
        var minute = m[2] ? parseInt(m[2], 10) : 0;
        if (hour < 1 || hour > 12 || minute > 59) return null;
        return { hour: hour, minute: minute, meridiem: m[3] ? (m[3].toLowerCase() === 'p' ? 'PM' : 'AM') : null };
    }

    function init(box) {
        var dateInput = box.querySelector('.ox-dt-date');
        var timeInput = box.querySelector('.ox-dt-time');
        var meridiemSelect = box.querySelector('.ox-dt-ampm');
        var hidden = box.querySelector('.ox-dt-value');
        if (!dateInput || !timeInput || !meridiemSelect || !hidden) return;

        function sync() {
            var parsed = parseTime(timeInput.value);
            if (!parsed) {
                hidden.value = '';
                timeInput.setCustomValidity('Enter a time like 9:30 and choose AM or PM.');
                return;
            }
            timeInput.setCustomValidity('');
            var meridiem = parsed.meridiem || meridiemSelect.value;
            var hour24 = parsed.hour % 12 + (meridiem === 'PM' ? 12 : 0);
            hidden.value = dateInput.value ? dateInput.value + 'T' + pad(hour24) + ':' + pad(parsed.minute) : '';
        }

        // Tidy what was typed into h:mm and move a typed "pm" into the AM / PM select.
        function normalize() {
            var parsed = parseTime(timeInput.value);
            if (!parsed) { sync(); return; }
            if (parsed.meridiem) meridiemSelect.value = parsed.meridiem;
            timeInput.value = parsed.hour + ':' + pad(parsed.minute);
            sync();
        }

        timeInput.addEventListener('input', sync);
        timeInput.addEventListener('blur', normalize);
        dateInput.addEventListener('change', sync);
        meridiemSelect.addEventListener('change', sync);
        normalize();
    }

    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('[data-dt-field]').forEach(init);
    });
})();
