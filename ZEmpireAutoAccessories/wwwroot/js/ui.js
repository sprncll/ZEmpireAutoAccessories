// Touches that belong to every screen. See wwwroot/css/ui.css.
//
//  - lists (table.zx-cards) read as cards on a phone: each cell is given
//    its column's name, the row's View link becomes a wide Open button, and
//    the whole card can be tapped;
//  - "Saved" pop-ups, from the server (data-toast on #zxToasts) or from a
//    screen (window.zxToast);
//  - Undo on deletes: a delete waits a few seconds, with an Undo, before
//    it is sent - nothing is gone until the bar runs out;
//  - pull down at the top of a page to reload it, on a touch screen;
//  - the dark mode button.
(function () {
    'use strict';

    var root = document.documentElement;
    var phone = window.matchMedia('(max-width: 767.98px)');

    // ---- lists as cards ------------------------------------------------------
    function text(el) { return (el.textContent || '').replace(/\s+/g, ' ').trim(); }

    function cardify(table) {
        var labels = [];
        var head = table.tHead && table.tHead.rows[table.tHead.rows.length - 1];
        if (head) {
            Array.prototype.forEach.call(head.cells, function (th) {
                for (var i = 0; i < (th.colSpan || 1); i++) { labels.push(text(th)); }
            });
        }
        Array.prototype.forEach.call(table.tBodies, function (body) {
            Array.prototype.forEach.call(body.rows, function (tr) {
                if (tr.cells.length === 1 && tr.cells[0].colSpan > 1) { tr.classList.add('zx-note-row'); return; }
                var col = 0;
                Array.prototype.forEach.call(tr.cells, function (td, i) {
                    var label = labels[col] || '';
                    col += td.colSpan || 1;
                    if (!td.hasAttribute('data-label')) { td.setAttribute('data-label', label); }
                    var last = i === tr.cells.length - 1;
                    var actions = td.querySelectorAll('.icon-btn, .btn, form button');
                    if (i > 0 && last && actions.length && (/^actions?$/i.test(label) || label === '' || td.querySelector('.icon-btn'))) {
                        td.classList.add('zx-actions');
                        var open = td.querySelector('a.icon-btn[title^="View"], a.icon-btn[title^="Open"], a.icon-btn[title*="details" i], a.icon-btn[href*="/Details"]');
                        if (open) {
                            open.classList.add('zx-open');
                            tr.classList.add('zx-card-link');
                            tr.setAttribute('data-open', open.getAttribute('href'));
                        }
                    } else if (i > 0 && text(td) === '' && !td.querySelector('img, input, select, svg, .badge')) {
                        td.classList.add('zx-empty');
                    }
                });
                // No View button, but the title is a link: the card opens that.
                if (!tr.hasAttribute('data-open')) {
                    var link = tr.cells[0] && tr.cells[0].querySelector('a[href]');
                    if (link) { tr.classList.add('zx-card-link'); tr.setAttribute('data-open', link.getAttribute('href')); }
                }
            });
        });
        table.addEventListener('click', function (e) {
            if (!phone.matches) { return; }
            if (e.target.closest('a, button, input, select, textarea, label, form, .dropdown')) { return; }
            var tr = e.target.closest('tr[data-open]');
            if (tr) { window.location.href = tr.getAttribute('data-open'); }
        });
    }

    // ---- pop-ups -----------------------------------------------------------
    var shelf = document.getElementById('zxToasts');
    var tick = '<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M20 6 9 17l-5-5"/></svg>';
    var bang = '<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="3" stroke-linecap="round"><path d="M12 6v8"/><path d="M12 19h.01"/></svg>';
    var bin = '<svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18"/><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6"/></svg>';

    function toast(message, opts) {
        opts = opts || {};
        if (!shelf) { return null; }
        var el = document.createElement('div');
        el.className = 'zx-toast' + (opts.danger ? ' is-danger' : '') + (opts.warn ? ' is-warn' : '');
        el.setAttribute('role', 'status');
        var ic = document.createElement('span');
        ic.className = 'zx-toast-ic';
        ic.innerHTML = opts.warn ? bang : opts.danger ? bin : tick;
        var msg = document.createElement('span');
        msg.className = 'zx-toast-msg';
        msg.textContent = message;
        el.appendChild(ic);
        el.appendChild(msg);
        var ms = opts.ms || 3200;
        if (opts.action) {
            var b = document.createElement('button');
            b.type = 'button';
            b.textContent = opts.action;
            b.addEventListener('click', function () { close(); if (opts.onAction) { opts.onAction(); } });
            el.appendChild(b);
            var bar = document.createElement('span');
            bar.className = 'zx-toast-bar';
            bar.innerHTML = '<i style="animation-duration:' + ms + 'ms"></i>';
            el.appendChild(bar);
        }
        shelf.appendChild(el);
        var timer = setTimeout(function () { close(); if (opts.onTimeout) { opts.onTimeout(); } }, ms);
        function close() {
            clearTimeout(timer);
            el.classList.add('is-leaving');
            setTimeout(function () { if (el.parentNode) { el.parentNode.removeChild(el); } }, 220);
        }
        return { close: close, el: el };
    }
    window.zxToast = toast;

    if (shelf && shelf.getAttribute('data-toast')) {
        toast(shelf.getAttribute('data-toast'), { danger: shelf.getAttribute('data-toast-kind') === 'deleted' });
    }

    // ---- Undo on deletes --------------------------------------------------------
    // A form that deletes is held back for a few seconds. Undo stops it; when
    // the bar runs out it is sent exactly as it would have been.
    var UNDO_MS = 5000;
    function deletes(form) {
        if (form.hasAttribute('data-no-undo')) { return false; }
        if (form.hasAttribute('data-undo')) { return true; }
        var action = (form.getAttribute('action') || '').split('?')[0];
        return (form.method || '').toLowerCase() === 'post'
            && /\/(Delete|DeleteConfirmed|Remove[A-Za-z]*)(\/|$)/.test(action);
    }
    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (e.defaultPrevented || !form || form.__zxSending || !deletes(form)) { return; }
        e.preventDefault();
        var submitter = e.submitter || null;
        if (form.__zxPending) { return; }
        form.__zxPending = true;
        var buttons = form.querySelectorAll('button, input[type=submit]');
        Array.prototype.forEach.call(buttons, function (b) { b.disabled = true; });
        var what = form.getAttribute('data-undo') || 'Deleting';
        toast(what + '…', {
            danger: true, action: 'Undo', ms: UNDO_MS,
            onAction: function () {
                form.__zxPending = false;
                Array.prototype.forEach.call(buttons, function (b) { b.disabled = false; });
                toast('Kept. Nothing was deleted.');
            },
            onTimeout: function () {
                Array.prototype.forEach.call(buttons, function (b) { b.disabled = false; });
                form.__zxSending = true;
                if (submitter && form.requestSubmit) { form.requestSubmit(submitter); } else { form.submit(); }
            }
        });
    });

    // ---- pull to refresh --------------------------------------------------------
    var touch = window.matchMedia('(pointer: coarse)').matches;
    var dirty = false;
    document.addEventListener('input', function (e) { if (e.target.closest && e.target.closest('form')) { dirty = true; } });
    if (touch && document.body.classList.contains('zx-app')) {
        var ptr = document.createElement('div');
        ptr.className = 'zx-ptr';
        ptr.innerHTML = '<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M21 12a9 9 0 1 1-3-6.7L21 8"/><path d="M21 3v5h-5"/></svg>';
        document.body.appendChild(ptr);
        var y0 = null, pull = 0;
        var NEED = 70;
        document.addEventListener('touchstart', function (e) {
            y0 = null;
            if (window.scrollY > 0 || e.touches.length !== 1 || dirty) { return; }
            if (root.classList.contains('zx-nav-open') || document.querySelector('.modal.show')) { return; }
            if (e.target.closest('canvas, [data-car3d], .dg-pop, input, textarea, select, .ss-menu, .zx-side, .table-responsive, [data-no-ptr]')) { return; }
            y0 = e.touches[0].clientY;
        }, { passive: true });
        document.addEventListener('touchmove', function (e) {
            if (y0 === null) { return; }
            pull = Math.max(0, (e.touches[0].clientY - y0) * 0.5);
            if (pull <= 0) { ptr.style.transform = ''; return; }
            var shown = Math.min(pull, NEED + 20);
            ptr.style.transform = 'translateY(' + (shown - 50) + 'px) rotate(' + (shown * 4) + 'deg)';
            ptr.classList.toggle('is-ready', pull >= NEED);
        }, { passive: true });
        document.addEventListener('touchend', function () {
            if (y0 === null) { return; }
            y0 = null;
            if (pull >= NEED) {
                ptr.classList.remove('is-ready');
                ptr.classList.add('is-loading');
                ptr.style.transform = 'translateY(' + (NEED - 50) + 'px)';
                window.location.reload();
            } else {
                ptr.style.transform = '';
            }
            pull = 0;
        });
    }

    // ---- dark mode -----------------------------------------------------------------
    var themeBtn = document.getElementById('zxThemeToggle');
    if (themeBtn) {
        themeBtn.addEventListener('click', function () {
            var dark = !root.classList.contains('zx-dark');
            root.classList.toggle('zx-dark', dark);
            try { localStorage.setItem('zx-theme', dark ? 'dark' : 'light'); } catch (e) { }
            themeBtn.setAttribute('aria-pressed', dark ? 'true' : 'false');
        });
        themeBtn.setAttribute('aria-pressed', root.classList.contains('zx-dark') ? 'true' : 'false');
    }

    // ---- "More" in the bottom bar opens the full menu ------------------------------------
    var more = document.getElementById('zxBnavMore');
    var navToggle = document.getElementById('zxNavToggle');
    if (more && navToggle) { more.addEventListener('click', function () { navToggle.click(); }); }

    Array.prototype.forEach.call(document.querySelectorAll('table.zx-cards'), cardify);
})();
