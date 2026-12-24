// Account reminder (Shared/Components/AccountReminder): hides reminders the user dismissed before and stores new dismissals.
(function () {
    'use strict';
    var prefix = 'idui-reminder-dismissed:';
    var isDismissed = function (key) {
        try { return localStorage.getItem(prefix + key) === '1'; } catch (e) { return false; }
    };
    var dismiss = function (key) {
        try { localStorage.setItem(prefix + key, '1'); } catch (e) { }
    };
    Array.prototype.forEach.call(document.querySelectorAll('[data-account-reminder]'), function (reminder) {
        var key = reminder.getAttribute('data-account-reminder');
        if (isDismissed(key)) {
            reminder.remove();
            return;
        }
        var button = reminder.querySelector('[data-account-reminder-dismiss]');
        if (!button) {
            return;
        }
        button.addEventListener('click', function (event) {
            // Keep the account menu open: Bootstrap closes dropdowns on document clicks.
            event.stopPropagation();
            dismiss(key);
            var menu = reminder.closest('.dropdown-menu');
            reminder.remove();
            var next = menu && (menu.querySelector('[data-account-menu-primary]') || menu.querySelector('.dropdown-item'));
            if (next) {
                next.focus();
            }
        });
    });
})();
