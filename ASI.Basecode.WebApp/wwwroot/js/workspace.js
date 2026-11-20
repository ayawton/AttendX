(() => {
    const toggle = document.querySelector('.sx-menu-toggle');
    const sidebar = document.getElementById('workspace-navigation');
    const dialog = document.querySelector('.sx-workspace-dialog');

    if (toggle && sidebar && dialog) {
        const shell = toggle.closest('.sx-shell');
        const nextSibling = sidebar.nextElementSibling;
        const mobile = window.matchMedia('(max-width: 860px)');

        toggle.addEventListener('click', () => {
            if (dialog.open || !mobile.matches) return;
            dialog.append(sidebar);
            dialog.showModal();
            toggle.setAttribute('aria-expanded', 'true');
            sidebar.querySelector('[aria-current="page"]')?.focus();
        });

        dialog.querySelector('.sx-menu-close')?.addEventListener('click', () => dialog.close());
        dialog.addEventListener('click', event => {
            if (event.target === dialog) dialog.close();
        });
        dialog.addEventListener('close', () => {
            shell.insertBefore(sidebar, nextSibling);
            toggle.setAttribute('aria-expanded', 'false');
            if (mobile.matches) toggle.focus();
        });

        mobile.addEventListener('change', () => {
            if (dialog.open) dialog.close();
        });

        shell?.classList.add('has-menu-toggle');
    }

    // Auto-submit select dropdowns marked with data-autosubmit across all workspaces
    document.querySelectorAll('select[data-autosubmit]').forEach(select => {
        select.addEventListener('change', () => {
            if (select.form) select.form.submit();
        });
    });

    // Auto-submit GET search inputs (no need to click a separate Search/Apply button)
    const FOCUS_KEY = 'sx_active_search_input';
    const savedSearchName = sessionStorage.getItem(FOCUS_KEY);
    if (savedSearchName) {
        sessionStorage.removeItem(FOCUS_KEY);
        const activeInput = document.querySelector(`form[method="get"] input[type="search"][name="${savedSearchName}"]`);
        if (activeInput) {
            activeInput.focus();
            const len = activeInput.value.length;
            try { activeInput.setSelectionRange(len, len); } catch { }
        }
    }

    document.querySelectorAll('form[method="get"] input[type="search"]').forEach(input => {
        let debounceTimer = null;
        const initialValue = input.value;

        input.addEventListener('input', () => {
            clearTimeout(debounceTimer);
            debounceTimer = setTimeout(() => {
                if (input.value !== initialValue && input.form) {
                    sessionStorage.setItem(FOCUS_KEY, input.name || 'q');
                    input.form.submit();
                }
            }, 450);
        });

        input.addEventListener('search', () => {
            clearTimeout(debounceTimer);
            if (input.value !== initialValue && input.form) {
                sessionStorage.setItem(FOCUS_KEY, input.name || 'q');
                input.form.submit();
            }
        });
    });
    // Shared AttendX confirmation / notice modal (replaces native confirm/alert/prompt across all workspaces).
    (function initConfirmDialogs() {
        const overlay = document.createElement('div');
        overlay.id = 'sxConfirmDialog';
        overlay.className = 'ux-modal-overlay';
        overlay.innerHTML =
            '<div class="ux-modal-dialog ux-confirm-dialog" role="alertdialog" aria-modal="true" aria-labelledby="sxConfirmTitle" aria-describedby="sxConfirmMessage">' +
            '  <div class="ux-confirm-body">' +
            '    <div class="ux-confirm-icon" id="sxConfirmIcon" aria-hidden="true">!</div>' +
            '    <div>' +
            '      <h2 class="ux-modal-title" id="sxConfirmTitle">Are you sure?</h2>' +
            '      <p class="ux-modal-subtitle ux-confirm-message" id="sxConfirmMessage"></p>' +
            '      <div class="ux-confirm-prompt-wrap" id="sxConfirmPromptWrap" hidden>' +
            '        <input type="text" class="ux-confirm-prompt-input" id="sxConfirmPromptInput" maxlength="500" />' +
            '      </div>' +
            '    </div>' +
            '  </div>' +
            '  <div class="ux-modal-footer">' +
            '    <button type="button" class="sx-btn sx-btn-outline" id="sxConfirmCancel">Cancel</button>' +
            '    <button type="button" class="sx-btn ux-confirm-ok" id="sxConfirmOk">Confirm</button>' +
            '  </div>' +
            '</div>';
        document.body.appendChild(overlay);

        const titleEl = document.getElementById('sxConfirmTitle');
        const messageEl = document.getElementById('sxConfirmMessage');
        const promptWrap = document.getElementById('sxConfirmPromptWrap');
        const promptInput = document.getElementById('sxConfirmPromptInput');
        const okBtn = document.getElementById('sxConfirmOk');
        const cancelBtn = document.getElementById('sxConfirmCancel');
        const iconEl = document.getElementById('sxConfirmIcon');
        let pendingForm = null;
        let lastFocused = null;

        function close() {
            pendingForm = null;
            overlay.style.display = 'none';
            document.body.style.overflow = '';
            if (lastFocused && typeof lastFocused.focus === 'function') {
                lastFocused.focus();
            }
            lastFocused = null;
        }

        function openDialog(opts) {
            lastFocused = document.activeElement;
            const tone = opts.tone === 'primary' ? 'primary' : 'danger';
            titleEl.textContent = opts.title || 'Are you sure?';
            messageEl.textContent = opts.message || '';
            okBtn.textContent = opts.okText || 'Confirm';
            okBtn.className = 'sx-btn ux-confirm-ok ux-confirm-ok-' + tone;
            iconEl.className = 'ux-confirm-icon ux-confirm-icon-' + tone;
            iconEl.textContent = tone === 'primary' ? '\u2713' : '!';
            cancelBtn.hidden = !!opts.alertOnly;

            if (opts.promptPlaceholder) {
                promptWrap.hidden = false;
                promptInput.value = '';
                promptInput.placeholder = opts.promptPlaceholder;
            } else {
                promptWrap.hidden = true;
                promptInput.value = '';
            }

            overlay.style.display = 'flex';
            document.body.style.overflow = 'hidden';
            if (opts.promptPlaceholder) {
                promptInput.focus();
            } else if (opts.alertOnly) {
                okBtn.focus();
            } else {
                cancelBtn.focus();
            }
        }

        document.addEventListener('submit', function (e) {
            const form = e.target;
            if (!form || !form.hasAttribute || !form.hasAttribute('data-confirm')) return;
            e.preventDefault();
            pendingForm = form;
            openDialog({
                tone: form.getAttribute('data-confirm-tone'),
                title: form.getAttribute('data-confirm-title'),
                message: form.getAttribute('data-confirm'),
                okText: form.getAttribute('data-confirm-ok'),
                alertOnly: false
            });
        }, true);

        document.addEventListener('click', function (e) {
            const btn = e.target.closest ? e.target.closest('[data-alert], [data-confirm-btn]') : null;
            if (!btn) return;
            e.preventDefault();
            pendingForm = null;
            const isAlert = btn.hasAttribute('data-alert');
            openDialog({
                tone: btn.getAttribute('data-confirm-tone') || (isAlert ? 'primary' : 'danger'),
                title: btn.getAttribute('data-confirm-title') || (isAlert ? 'Notice' : 'Are you sure?'),
                message: btn.getAttribute('data-alert') || btn.getAttribute('data-confirm-btn'),
                okText: btn.getAttribute('data-confirm-ok') || (isAlert ? 'OK' : 'Confirm'),
                promptPlaceholder: btn.getAttribute('data-confirm-prompt'),
                alertOnly: isAlert
            });
        });

        okBtn.addEventListener('click', function () {
            const form = pendingForm;
            close();
            if (form) form.submit();
        });
        cancelBtn.addEventListener('click', close);

        var qSelects = Array.prototype.slice.call(document.querySelectorAll('select[name$=".QuestionId"]'));
        if (qSelects.length > 0) {
            function syncSecurityQuestionOptions() {
                var chosen = {};
                qSelects.forEach(function (sel) {
                    var val = sel.value;
                    if (val && val !== '0') {
                        if (chosen[val]) {
                            sel.value = '0';
                        } else {
                            chosen[val] = sel;
                        }
                    }
                });
                qSelects.forEach(function (sel) {
                    Array.prototype.forEach.call(sel.options, function (opt) {
                        if (!opt.value || opt.value === '0') return;
                        var usedElsewhere = chosen[opt.value] && chosen[opt.value] !== sel;
                        opt.disabled = !!usedElsewhere;
                        opt.hidden = !!usedElsewhere;
                    });
                });
            }
            qSelects.forEach(function (sel) {
                sel.addEventListener('change', syncSecurityQuestionOptions);
            });
            syncSecurityQuestionOptions();
        }
        overlay.addEventListener('click', function (e) {
            if (e.target === overlay) close();
        });
        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape' && overlay.style.display === 'flex') close();
        });
    })();
})();
