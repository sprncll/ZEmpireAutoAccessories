// The walkaround's three views - the drawing, the 3D car and the panel list -
// kept in step. The list's condition boxes and notes are what the form
// posts; the drawing and the car only read and set them, so whichever way a
// panel is recorded, it saves the same way.
(function () {
    // car3d.js sits beside this file, wherever the site is hosted.
    var here = (document.currentScript && document.currentScript.src) || '/js/walkaround.js';
    var car3dUrl = here.replace(/walkaround\.js(\?.*)?$/, 'car3d.js');

    var root = document.querySelector('[data-wa]');
    if (!root || root.dataset.ready) { return; }
    root.dataset.ready = '1';

    var palette = JSON.parse(root.dataset.palette || '{}');
    var choices = JSON.parse(root.dataset.choices || '[]');
    var GOOD = choices[0], NA = choices[choices.length - 1];

    // --- reading and writing a panel ---------------------------------------

    function rowOf(id) { return root.querySelector('[data-row="' + id + '"]'); }
    function selectOf(id) { var r = rowOf(id); return r && r.querySelector('select[name="existingCondition"]'); }
    function notesOf(id) { var r = rowOf(id); return r && r.querySelector('textarea[name="notes"]'); }

    // The same rule as PanelConditions.ToneOf on the server.
    function toneOf(condition, notes) {
        condition = (condition || '').trim();
        if (!condition) { return (notes || '').trim() ? 'Noted' : 'NotRecorded'; }
        var lower = condition.toLowerCase();
        if (lower === GOOD.toLowerCase()) { return 'Clear'; }
        if (lower === NA.toLowerCase()) { return 'NotApplicable'; }
        return choices.some(function (c) { return c.toLowerCase() === lower; }) ? 'Issue' : 'Noted';
    }

    function toneById(id) {
        var s = selectOf(id), n = notesOf(id);
        return toneOf(s ? s.value : '', n ? n.value : '');
    }

    var dotClass = { Clear: 'is-good', Issue: 'is-bad', Noted: 'is-info', NotApplicable: 'is-muted', NotRecorded: '' };
    var listeners = [];

    function paint(id) {
        var tone = toneById(id);
        var colours = palette[tone] || palette.NotRecorded;
        root.querySelectorAll('.dg-panel[data-panel-id="' + id + '"]').forEach(function (shape) {
            shape.setAttribute('fill', colours.fill);
            shape.setAttribute('stroke', colours.stroke);
            if (tone === 'NotApplicable') { shape.setAttribute('stroke-dasharray', '6 4'); }
            else { shape.removeAttribute('stroke-dasharray'); }
            var title = shape.querySelector('title');
            var s = selectOf(id);
            if (title) { title.textContent = nameOf(id) + (s && s.value ? ': ' + s.value : ''); }
        });
        root.querySelectorAll('[data-dot="' + id + '"]').forEach(function (dot) {
            dot.className = 'wa-dot ' + dotClass[tone];
        });
        var row = rowOf(id);
        if (row) { row.classList.toggle('has-issue', tone === 'Issue'); }
        listeners.forEach(function (fn) { fn(id, tone); });
    }

    function nameOf(id) { var r = rowOf(id); return r ? r.dataset.name : ''; }

    // A change typed in the list repaints the drawing and the car too.
    root.addEventListener('change', function (e) {
        var row = e.target.closest && e.target.closest('[data-row]');
        if (row) { paint(row.dataset.row); }
    });
    root.addEventListener('input', function (e) {
        var row = e.target.closest && e.target.closest('[data-row]');
        if (row && e.target.name === 'notes') { paint(row.dataset.row); }
    });

    // --- the picker a tap opens --------------------------------------------

    var pop = root.querySelector('[data-pop]');
    document.body.appendChild(pop);
    var popName = pop.querySelector('[data-pop-name]');
    var popChoices = pop.querySelector('[data-pop-choices]');
    var popNotes = pop.querySelector('[data-pop-notes]');
    var openId = null;

    choices.forEach(function (choice) {
        var b = document.createElement('button');
        b.type = 'button';
        b.className = 'dg-choice';
        b.dataset.value = choice;
        var colours = palette[toneOf(choice, '')];
        b.innerHTML = '<i style="background:' + colours.stroke + '"></i>';
        b.appendChild(document.createTextNode(choice));
        popChoices.appendChild(b);
    });

    function setCondition(value) {
        var s = selectOf(openId);
        if (!s) { return; }
        s.value = value;
        s.dispatchEvent(new Event('change', { bubbles: true }));
        markChoice();
    }

    function markChoice() {
        var s = selectOf(openId);
        popChoices.querySelectorAll('.dg-choice').forEach(function (b) {
            b.classList.toggle('is-on', !!s && s.value.toLowerCase() === b.dataset.value.toLowerCase());
        });
    }

    function open(id, x, y) {
        if (!rowOf(id)) { return; }
        openId = String(id);
        popName.textContent = nameOf(id);
        var n = notesOf(id);
        popNotes.value = n ? n.value : '';
        markChoice();
        root.querySelectorAll('.dg-panel').forEach(function (p) {
            p.classList.toggle('is-picked', p.dataset.panelId === openId);
        });
        pop.hidden = false;
        // Beside the tap, kept on the screen - and pinned to the page rather
        // than the window, so it scrolls with the panel it is about instead
        // of closing (a tap near the edge scrolls the page by itself).
        var w = pop.offsetWidth, h = pop.offsetHeight;
        var left = Math.min(Math.max(12, x + 14), window.innerWidth - w - 12);
        var top = y + 14 + h > window.innerHeight - 12 ? Math.max(12, y - h - 14) : y + 14;
        pop.style.left = (left + window.scrollX) + 'px';
        pop.style.top = (top + window.scrollY) + 'px';
    }

    function close() {
        pop.hidden = true;
        openId = null;
        root.querySelectorAll('.dg-panel.is-picked').forEach(function (p) { p.classList.remove('is-picked'); });
    }

    popChoices.addEventListener('click', function (e) {
        var b = e.target.closest('.dg-choice');
        if (b) { setCondition(b.dataset.value); }
    });
    pop.querySelector('[data-pop-reset]').addEventListener('click', function () {
        setCondition('');
        popNotes.value = '';
        var n = notesOf(openId);
        if (n) { n.value = ''; paint(openId); }
    });
    popNotes.addEventListener('input', function () {
        var n = notesOf(openId);
        if (n) { n.value = popNotes.value; paint(openId); }
    });
    pop.querySelectorAll('[data-pop-close]').forEach(function (b) { b.addEventListener('click', close); });
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && !pop.hidden) { close(); } });
    document.addEventListener('pointerdown', function (e) {
        if (pop.hidden || pop.contains(e.target)) { return; }
        if (e.target.closest && (e.target.closest('.dg-panel') || e.target.closest('.dg-chip') || e.target.closest('[data-car3d]'))) { return; }
        close();
    });

    // Taps on the drawing and on the chips for panels it has no shape for.
    root.addEventListener('click', function (e) {
        var target = e.target.closest && (e.target.closest('.dg-panel') || e.target.closest('.dg-chip'));
        if (!target) { return; }
        open(target.dataset.panelId, e.clientX, e.clientY);
    });
    root.addEventListener('keydown', function (e) {
        var shape = e.target.closest && e.target.closest('.dg-panel');
        if (shape && (e.key === 'Enter' || e.key === ' ')) {
            e.preventDefault();
            var r = shape.getBoundingClientRect();
            open(shape.dataset.panelId, r.left + r.width / 2, r.top + r.height / 2);
        }
    });

    // --- the tabs -----------------------------------------------------------

    var car = null, carListener = null;
    var shared = root.querySelector('[data-shared]');

    function show(view) {
        root.querySelectorAll('.wa-tab').forEach(function (t) { t.classList.toggle('is-on', t.dataset.view === view); });
        root.querySelectorAll('.wa-pane').forEach(function (p) { p.hidden = p.dataset.pane !== view; });
        if (shared) { shared.hidden = view === 'list'; }
        close();
        try { localStorage.setItem('wa-view', view); } catch (e) { /* private window */ }
        if (view === '3d') { mount3d(); }
    }

    root.querySelectorAll('.wa-tab').forEach(function (t) {
        t.addEventListener('click', function () { show(t.dataset.view); });
    });

    function mount3d() {
        if (car) { car.wake && car.wake(); return; }
        var box = root.querySelector('[data-car3d]');
        car = { pending: true };
        var keyPanels = JSON.parse(root.dataset.keyPanels || '{}');
        var tones = {};
        Object.keys(keyPanels).forEach(function (k) { tones[keyPanels[k]] = toneById(keyPanels[k]); });

        import(car3dUrl).then(function (m) {
            car = m.mount(box, {
                profile: JSON.parse(root.dataset.profile),
                palette: palette,
                keyPanels: keyPanels,
                names: Object.keys(keyPanels).reduce(function (acc, k) { acc[keyPanels[k]] = nameOf(keyPanels[k]); return acc; }, {}),
                tones: tones,
                onPick: function (id, x, y) { open(id, x, y); }
            });
            carListener = function (id, tone) { car.setTone(id, tone); };
            listeners.push(carListener);
        }).catch(function () {
            box.innerHTML = '<div class="car3d-msg">The 3D view could not start on this device. The diagram and the panel list still work.</div>';
            car = null;
        });
    }

    // --- the body style -------------------------------------------------------
    // On a new checklist the job order can change after the page has loaded,
    // and with it the vehicle: redraw the car in that vehicle's body style.
    // What has been recorded is in the list, so it survives the redraw.
    var jobStyles = root.dataset.jobStyles ? JSON.parse(root.dataset.jobStyles) : null;
    var jobSelect = document.querySelector('select[name="JobOrderID"]');
    if (jobStyles && jobSelect) {
        jobSelect.addEventListener('change', function () {
            var key = jobStyles[jobSelect.value] || 'sedan';
            if (key !== root.dataset.style) { redraw(key); }
        });
    }

    function redraw(key) {
        root.dataset.style = key;
        fetch(root.dataset.drawingUrl + '?style=' + encodeURIComponent(key), { credentials: 'same-origin' })
            .then(function (r) { if (!r.ok) { throw new Error(r.status); } return r.json(); })
            .then(function (d) {
                if (root.dataset.style !== d.style) { return; }   // another pick overtook this one
                close();
                root.dataset.profile = d.profile;
                root.dataset.keyPanels = JSON.stringify(d.keyPanels);
                root.querySelector('.dg-wrap').innerHTML = d.svg;
                var name = root.querySelector('[data-style-name]');
                if (name) { name.textContent = d.name; }
                var like = root.querySelector('[data-style-like]');
                if (like) { like.textContent = 'like ' + d.like; }

                var extras = root.querySelector('.dg-extras');
                var chips = extras.querySelector('.dg-chips');
                chips.innerHTML = '';
                d.extras.forEach(function (e) {
                    var b = document.createElement('button');
                    b.type = 'button';
                    b.className = 'dg-chip';
                    b.dataset.panelId = e.id;
                    var dot = document.createElement('span');
                    dot.className = 'wa-dot';
                    dot.dataset.dot = e.id;
                    b.appendChild(dot);
                    b.appendChild(document.createTextNode(e.name));
                    chips.appendChild(b);
                });
                extras.hidden = d.extras.length === 0;

                // The 3D car is rebuilt in the new shape the next time it shows.
                if (car && car.dispose) { car.dispose(); }
                if (carListener) { listeners.splice(listeners.indexOf(carListener), 1); carListener = null; }
                car = null;
                root.querySelector('[data-car3d]').innerHTML = '<div class="car3d-msg">Loading the 3D car&hellip;</div>';

                root.querySelectorAll('[data-row]').forEach(function (r) { paint(r.dataset.row); });
                var on = root.querySelector('.wa-tab.is-on');
                if (on && on.dataset.view === '3d') { mount3d(); }
            })
            .catch(function () { /* the drawing already on the page still works */ });
    }

    var saved = null;
    try { saved = localStorage.getItem('wa-view'); } catch (e) { /* private window */ }
    if (saved === '3d' || saved === 'list') { show(saved); }
})();
