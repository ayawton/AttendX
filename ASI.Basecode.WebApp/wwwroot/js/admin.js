// ==========================================================================
// AttendX - Admin Portal Logic (admin.js)
// ==========================================================================

document.addEventListener('DOMContentLoaded', function () {
    initOrgViewSwitcher();
    initModalEscClose();
    initToggleSwitches();
    initLogAccordions();
    initLogFilterButtons();
    initLogSearch();
    initAdminEventFilters();
    initUserAdmin();
    initOrgAdmin();
    // initConfirmDialogs moved to workspace.js
});

/**
 * View switcher between Floating Cards Grid and Table List
 */
function initOrgViewSwitcher() {
    var btnGrid = document.getElementById('btnViewGrid');
    var btnTable = document.getElementById('btnViewTable');
    var gridView = document.getElementById('orgGridView');
    var tableView = document.getElementById('orgTableView');

    if (!btnGrid || !btnTable || !gridView || !tableView) return;

    btnGrid.addEventListener('click', function () {
        setView('grid');
    });

    btnTable.addEventListener('click', function () {
        setView('table');
    });

    function setView(view) {
        if (view === 'grid') {
            gridView.style.display = 'block';
            tableView.style.display = 'none';
            btnGrid.classList.add('is-active');
            btnTable.classList.remove('is-active');
        } else {
            gridView.style.display = 'none';
            tableView.style.display = 'block';
            btnTable.classList.add('is-active');
            btnGrid.classList.remove('is-active');
        }
    }
}

/**
 * Add User Modal Controls
 */
window.openAddUserModal = function () {
    var modal = document.getElementById('addUserModal');
    if (modal) {
        modal.style.display = 'flex';
        document.body.style.overflow = 'hidden';
    }
};

window.closeAddUserModal = function () {
    window.closeAdminModal('addUserModal');
};

// Generic open / close for the admin modals (add user, edit user, edit organization)
window.openAdminModal = function (id) {
    var modal = document.getElementById(id);
    if (modal) {
        modal.style.display = 'flex';
        document.body.style.overflow = 'hidden';
    }
};

window.closeAdminModal = function (id) {
    var modal = document.getElementById(id);
    if (modal) {
        modal.style.display = 'none';
        document.body.style.overflow = '';
    }
};

function initModalEscClose() {
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') {
            document.querySelectorAll('.ux-modal-overlay').forEach(function (m) {
                if (m.style.display === 'flex') {
                    window.closeAdminModal(m.id);
                }
            });
        }
    });
}

/**
 * Interactive On/Off Toggle Switches
 * Automatically switches text between 'Active' and 'Disabled'
 */
function initToggleSwitches() {
    document.addEventListener('change', function (e) {
        if (e.target && e.target.classList.contains('ux-toggle-input')) {
            var wrapper = e.target.closest('.ux-toggle-wrapper');
            if (wrapper) {
                var statusSpan = wrapper.querySelector('.ux-toggle-status');
                if (statusSpan) {
                    statusSpan.textContent = e.target.checked ? 'Active' : 'Disabled';
                }
            }
        }
    });
}

/**
 * Activity Log Accordion Expand / Collapse
 */
function initLogAccordions() {
    document.addEventListener('click', function (e) {
        var btn = e.target.closest('.log-accordion-btn');
        if (btn) {
            var card = btn.closest('.log-detail-card');
            if (card) {
                var content = card.querySelector('.log-accordion-content');
                if (content) {
                    var isOpen = content.classList.contains('is-open');
                    content.classList.toggle('is-open', !isOpen);
                    btn.classList.toggle('is-open', !isOpen);
                }
            }
        }
    });
}

/**
 * Activity Log Filter Pill Groups
 */
function initLogFilterButtons() {
    document.querySelectorAll('.log-pill-group').forEach(function (group) {
        group.addEventListener('click', function (e) {
            var btn = e.target.closest('.log-filter-btn');
            if (btn) {
                group.querySelectorAll('.log-filter-btn').forEach(function (b) {
                    b.classList.remove('is-active');
                });
                btn.classList.add('is-active');
            }
        });
    });
}

/**
 * Activity Log Instant Search Filter
 */
function initLogSearch() {
    var searchInput = document.querySelector('.log-search-input');
    if (!searchInput) return;

    searchInput.addEventListener('input', function () {
        var query = this.value.toLowerCase().trim();
        var items = document.querySelectorAll('.log-timeline .log-item');
        var countEl = document.querySelector('.log-results-count');
        var visibleCount = 0;

        items.forEach(function (item) {
            var text = item.textContent.toLowerCase();
            if (!query || text.indexOf(query) !== -1) {
                item.style.display = 'flex';
                visibleCount++;
            } else {
                item.style.display = 'none';
            }
        });

        if (countEl) {
            countEl.textContent = visibleCount + ' Result' + (visibleCount === 1 ? '' : 's');
        }
    });
}

/**
 * Admin Events Oversight Filters (Search + Status)
 */
function initAdminEventFilters() {
    var searchInput = document.getElementById('adminEventSearch');
    var statusSelect = document.getElementById('adminEventStatusFilter');
    var cards = document.querySelectorAll('#adminEventsGrid .adm-event-card');
    if (!cards.length) return;

    function filterEvents() {
        var query = searchInput ? searchInput.value.toLowerCase().trim() : '';
        var status = statusSelect ? statusSelect.value.toLowerCase().trim() : '';

        cards.forEach(function (card) {
            var text = card.textContent.toLowerCase();
            var cardStatus = (card.getAttribute('data-status') || '').toLowerCase();

            var matchesQuery = !query || text.indexOf(query) !== -1;
            var matchesStatus = !status || cardStatus === status;

            card.style.display = (matchesQuery && matchesStatus) ? 'flex' : 'none';
        });
    }

    if (searchInput) searchInput.addEventListener('input', filterEvents);
    if (statusSelect) statusSelect.addEventListener('change', filterEvents);
}


/**
 * Users page: edit modal, staff organization field, auto-submitting filters
 */
function initUserAdmin() {
    // Show the organization choice only for the Staff role
    function syncOrgField(select) {
        var form = select.closest('form');
        if (!form) return;
        var wrap = form.querySelector('[data-org-field]');
        if (wrap) wrap.style.display = select.value === 'Staff' ? '' : 'none';
    }

    document.querySelectorAll('select[data-role-select]').forEach(function (select) {
        syncOrgField(select);
        select.addEventListener('change', function () { syncOrgField(select); });
    });

    // Filters re-load the list when changed
    document.querySelectorAll('form[data-auto-filter] select').forEach(function (select) {
        select.addEventListener('change', function () { select.form.submit(); });
    });

    // Edit buttons carry the row data
    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-edit-user]');
        if (!btn) return;
        var form = document.getElementById('editUserForm');
        if (!form) return;
        window.fillEditUserForm({
            id: btn.getAttribute('data-id'),
            firstName: btn.getAttribute('data-first'),
            lastName: btn.getAttribute('data-last'),
            email: btn.getAttribute('data-email'),
            loginId: btn.getAttribute('data-login'),
            program: btn.getAttribute('data-program'),
            role: btn.getAttribute('data-role'),
            organizationId: btn.getAttribute('data-org')
        });
        window.openAdminModal('editUserModal');
    });
}

window.fillEditUserForm = function (d) {
    var form = document.getElementById('editUserForm');
    if (!form) return;
    form.elements['Id'].value = d.id || '';
    form.elements['FirstName'].value = d.firstName || '';
    form.elements['LastName'].value = d.lastName || '';
    form.elements['Email'].value = d.email || '';
    form.elements['LoginId'].value = d.loginId || '';
    form.elements['Password'].value = '';

    var program = form.elements['Program'];
    var wanted = d.program || '';
    var found = false;
    for (var i = 0; i < program.options.length; i++) {
        if (program.options[i].value === wanted) { found = true; }
    }
    if (!found && wanted) {
        var opt = document.createElement('option');
        opt.value = wanted;
        opt.textContent = wanted;
        program.appendChild(opt);
    }
    program.value = wanted;

    var role = form.elements['Role'];
    var roleFound = false;
    for (var j = 0; j < role.options.length; j++) {
        if (role.options[j].value === d.role) { roleFound = true; }
    }
    if (!roleFound && d.role) {
        var ro = document.createElement('option');
        ro.value = d.role;
        ro.textContent = d.role + ' (current)';
        role.appendChild(ro);
    }
    role.value = d.role || 'Student';
    role.dispatchEvent(new Event('change'));

    if (form.elements['OrganizationId']) {
        form.elements['OrganizationId'].value = d.organizationId || '';
    }
};

/**
 * Organization page: edit modal and filters
 */
function initOrgAdmin() {
    document.querySelectorAll('form[data-org-filter] select').forEach(function (select) {
        select.addEventListener('change', function () { select.form.submit(); });
    });

    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-edit-org]');
        if (!btn) return;
        window.fillEditOrgForm({
            id: btn.getAttribute('data-id'),
            name: btn.getAttribute('data-name'),
            description: btn.getAttribute('data-description'),
            program: btn.getAttribute('data-program'),
            contactEmail: btn.getAttribute('data-email'),
            firstName: btn.getAttribute('data-first'),
            lastName: btn.getAttribute('data-last'),
            code: btn.getAttribute('data-code')
        });
        window.openAdminModal('editOrgModal');
    });
}

window.fillEditOrgForm = function (d) {
    var form = document.getElementById('editOrgForm');
    if (!form) return;
    form.elements['Id'].value = d.id || '';
    form.elements['Name'].value = d.name || '';
    form.elements['Description'].value = d.description || '';
    form.elements['Program'].value = d.program || '';
    form.elements['ContactEmail'].value = d.contactEmail || '';
    form.elements['AdminFirstName'].value = d.firstName || '';
    form.elements['AdminLastName'].value = d.lastName || '';
    form.elements['NewPassword'].value = '';
    var code = document.getElementById('editOrgCode');
    if (code) code.textContent = d.code || '';
};

/**
 * Custom confirm dialog (replaces the browser's "localhost says" confirm box).
 * Any <form data-confirm="message"> asks first. Optional attributes:
 *   data-confirm-title, data-confirm-ok (button text), data-confirm-tone ("danger" or "primary").
 */
function initConfirmDialogs() {
    var overlay = document.createElement('div');
    overlay.id = 'adminConfirmDialog';
    overlay.className = 'ux-modal-overlay';
    overlay.innerHTML =
        '<div class="ux-modal-dialog ux-confirm-dialog" role="alertdialog" aria-modal="true" aria-labelledby="adminConfirmTitle" aria-describedby="adminConfirmMessage">' +
        '  <div class="ux-confirm-body">' +
        '    <div class="ux-confirm-icon" id="adminConfirmIcon" aria-hidden="true">!</div>' +
        '    <div>' +
        '      <h2 class="ux-modal-title" id="adminConfirmTitle">Are you sure?</h2>' +
        '      <p class="ux-modal-subtitle ux-confirm-message" id="adminConfirmMessage"></p>' +
        '    </div>' +
        '  </div>' +
        '  <div class="ux-modal-footer">' +
        '    <button type="button" class="sx-btn sx-btn-outline" id="adminConfirmCancel">Cancel</button>' +
        '    <button type="button" class="sx-btn ux-confirm-ok" id="adminConfirmOk">Confirm</button>' +
        '  </div>' +
        '</div>';
    document.body.appendChild(overlay);

    var titleEl = document.getElementById('adminConfirmTitle');
    var messageEl = document.getElementById('adminConfirmMessage');
    var okBtn = document.getElementById('adminConfirmOk');
    var cancelBtn = document.getElementById('adminConfirmCancel');
    var iconEl = document.getElementById('adminConfirmIcon');
    var pendingForm = null;

    function close() {
        pendingForm = null;
        window.closeAdminModal('adminConfirmDialog');
    }

    function open(form) {
        pendingForm = form;
        var tone = form.getAttribute('data-confirm-tone') === 'primary' ? 'primary' : 'danger';
        titleEl.textContent = form.getAttribute('data-confirm-title') || 'Are you sure?';
        messageEl.textContent = form.getAttribute('data-confirm');
        okBtn.textContent = form.getAttribute('data-confirm-ok') || 'Confirm';
        okBtn.className = 'sx-btn ux-confirm-ok ux-confirm-ok-' + tone;
        iconEl.className = 'ux-confirm-icon ux-confirm-icon-' + tone;
        window.openAdminModal('adminConfirmDialog');
        cancelBtn.focus();
    }

    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!form || !form.hasAttribute || !form.hasAttribute('data-confirm')) return;
        e.preventDefault();
        open(form);
    }, true);

    okBtn.addEventListener('click', function () {
        var form = pendingForm;
        close();
        if (form) form.submit();
    });
    cancelBtn.addEventListener('click', close);
    overlay.addEventListener('click', function (e) {
        if (e.target === overlay) close();
    });
}
