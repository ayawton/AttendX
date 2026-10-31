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
    var modal = document.getElementById('addUserModal');
    if (modal) {
        modal.style.display = 'none';
        document.body.style.overflow = '';
    }
};

function initModalEscClose() {
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') {
            closeAddUserModal();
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
