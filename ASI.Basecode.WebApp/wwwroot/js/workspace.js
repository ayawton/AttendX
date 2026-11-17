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
})();
