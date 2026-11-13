(() => {
    const toggle = document.querySelector('.sx-menu-toggle');
    const sidebar = document.getElementById('workspace-navigation');
    const dialog = document.querySelector('.sx-workspace-dialog');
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

    dialog.querySelector('.sx-menu-close').addEventListener('click', () => dialog.close());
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

    shell.classList.add('has-menu-toggle');
})();
