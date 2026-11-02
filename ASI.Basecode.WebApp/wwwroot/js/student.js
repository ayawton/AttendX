/* AttendX student workspace: small behaviours shared by every student screen. */
(function () {
    'use strict';

    // Filters that apply as soon as they change (Browse events: status and sort).
    document.querySelectorAll('select[data-autosubmit]').forEach(function (select) {
        select.addEventListener('change', function () {
            if (select.form) { select.form.submit(); }
        });
    });

    // "Are you sure?" before cancelling a registration or leaving a waitlist.
    document.querySelectorAll('form[data-confirm]').forEach(function (form) {
        form.addEventListener('submit', function (event) {
            if (!window.confirm(form.getAttribute('data-confirm'))) {
                event.preventDefault();
            }
        });
    });

    // Stop a double click from sending a form twice (register, cancel, save).
    document.querySelectorAll('.sx-content form[method="post"]').forEach(function (form) {
        form.addEventListener('submit', function (event) {
            if (event.defaultPrevented) { return; }
            if (form.getAttribute('data-submitting') === 'true') {
                event.preventDefault();
                return;
            }
            form.setAttribute('data-submitting', 'true');
            window.setTimeout(function () { form.removeAttribute('data-submitting'); }, 4000);
        });
    });
})();
