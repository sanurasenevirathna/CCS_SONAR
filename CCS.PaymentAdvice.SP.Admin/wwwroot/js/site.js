// ============================================================
// CCS Admin Portal — Site JavaScript
// Centralized Collection System — Ceylinco Life Insurance
// ============================================================

// ── Brand color constant ──
var CCS_BRAND = '#9C0423';

// ============================================================
// SweetAlert2 Helper — CCS.alert
// Standardized, reusable alert methods across all modules
// ============================================================
var CCS = CCS || {};
CCS.alert = {

    // ── Success notification (auto-dismiss 3s) ──
    success: function (message, title) {
        return Swal.fire({
            icon: 'success',
            title: title || 'Success',
            text: message,
            confirmButtonColor: CCS_BRAND,
            timer: 3000,
            timerProgressBar: true,
            showConfirmButton: true
        });
    },

    // ── Error notification ──
    error: function (message, title) {
        return Swal.fire({
            icon: 'error',
            title: title || 'Error',
            text: message,
            confirmButtonColor: CCS_BRAND
        });
    },

    // ── Warning notification ──
    warning: function (message, title) {
        return Swal.fire({
            icon: 'warning',
            title: title || 'Warning',
            text: message,
            confirmButtonColor: CCS_BRAND
        });
    },

    // ── Info notification ──
    info: function (message, title) {
        return Swal.fire({
            icon: 'info',
            title: title || 'Information',
            text: message,
            confirmButtonColor: CCS_BRAND
        });
    },

    // ── Confirmation dialog (for destructive actions) ──
    confirm: function (options) {
        var opts = options || {};
        return Swal.fire({
            title: opts.title || 'Are you sure?',
            html: opts.message || opts.html || '',
            icon: opts.icon || 'warning',
            showCancelButton: true,
            confirmButtonColor: opts.confirmColor || CCS_BRAND,
            cancelButtonColor: '#6c757d',
            confirmButtonText: opts.confirmText || 'Yes, proceed',
            cancelButtonText: opts.cancelText || 'Cancel',
            reverseButtons: true
        });
    },

    // ── API Key display (special styled dialog) ──
    showApiKey: function (introText, apiKey) {
        return Swal.fire({
            icon: 'success',
            title: 'Operation Successful',
            html: '<p class="mb-2">' + introText + '</p>' +
                '<div style="background:#f8f9fa;border:1px solid #dee2e6;border-radius:8px;padding:16px;margin:12px 0;">' +
                '<div style="font-size:11px;text-transform:uppercase;letter-spacing:1px;color:#6c757d;margin-bottom:8px;">Your API Key</div>' +
                '<div style="font-family:monospace;font-size:13px;word-break:break-all;color:#9C0423;font-weight:600;" id="swalApiKey">' + apiKey + '</div>' +
                '</div>' +
                '<button type="button" class="btn btn-sm btn-outline-secondary mt-1" onclick="navigator.clipboard.writeText(document.getElementById(\'swalApiKey\').textContent).then(function(){this.innerHTML=\'<i class=bi-check2></i> Copied!\'}.bind(this))"><i class="bi bi-clipboard"></i> Copy Key</button>' +
                '<p class="text-danger mt-3 mb-0" style="font-size:12px;"><i class="bi bi-exclamation-triangle me-1"></i>Save this key securely. It will not be shown again.</p>',
            confirmButtonColor: CCS_BRAND,
            confirmButtonText: 'I Have Saved The Key',
            allowOutsideClick: false,
            width: 520
        });
    }
};

// ============================================================
// Sidebar Toggle (mobile responsive)
// ============================================================
function toggleSidebar() {
    var sidebar = document.getElementById('sidebar');
    var overlay = document.getElementById('sidebarOverlay');
    if (sidebar && overlay) {
        sidebar.classList.toggle('show');
        overlay.classList.toggle('show');
    }
}

// ============================================================
// Auto-attach SweetAlert2 Confirm to forms
// Forms with data-swal-confirm attribute get intercepted
// ============================================================
document.addEventListener('DOMContentLoaded', function () {

    document.querySelectorAll('form[data-swal-confirm]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            e.preventDefault();
            var message = form.getAttribute('data-swal-confirm');
            var title = form.getAttribute('data-swal-title') || 'Are you sure?';
            var btnText = form.getAttribute('data-swal-btn') || 'Yes, proceed';
            var btnColor = form.getAttribute('data-swal-color') || CCS_BRAND;

            CCS.alert.confirm({
                title: title,
                message: message,
                confirmText: btnText,
                confirmColor: btnColor
            }).then(function (result) {
                if (result.isConfirmed) {
                    form.removeAttribute('data-swal-confirm');
                    form.submit();
                }
            });
        });
    });
});
