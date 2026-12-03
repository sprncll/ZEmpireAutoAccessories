// In / Out on a row of the Inventory list asks why before the stock moves.
//
// The row's own form still does the posting: this only fills its reason,
// note and unit cost and then submits it with the button that was pressed.
// Without JavaScript, or before Database/AddStockLedger.sql has been run, the
// buttons post straight away as they always did.
(function () {
    var table = document.getElementById('stockTable');
    var pop = document.getElementById('movePop');
    if (!table || !pop || table.getAttribute('data-ledger') !== '1') { return; }

    var reasons = JSON.parse(table.getAttribute('data-reasons') || '{}');
    // Costs are the owner's: the field is not offered to anyone else.
    var costsAllowed = table.getAttribute('data-costs') === '1';
    document.body.appendChild(pop);

    var title = document.getElementById('movePopTitle');
    var sub = document.getElementById('movePopSub');
    var list = document.getElementById('movePopReasons');
    var costWrap = document.getElementById('movePopCostWrap');
    var cost = document.getElementById('movePopCost');
    var costUnit = document.getElementById('movePopCostUnit');
    var note = document.getElementById('movePopNote');
    var go = document.getElementById('movePopGo');

    var current = null; // { form, button, dir, row }

    function chosen() {
        var r = list.querySelector('input:checked');
        return r ? r.value : '';
    }

    function syncCost() {
        // What a delivery cost is worth asking; a customer's return is not.
        var r = chosen();
        costWrap.hidden = !(costsAllowed && current && current.dir === 'IN' && (r === 'Delivery' || r === 'Opening'));
    }

    function buildReasons(dir) {
        list.innerHTML = '';
        (reasons[dir] || []).forEach(function (r, i) {
            var id = 'mvr-' + dir + '-' + i;
            var input = document.createElement('input');
            input.type = 'radio';
            input.name = 'mvReason';
            input.id = id;
            input.value = r.code;
            // A stock-in is almost always a delivery; a stock-out is too
            // varied to guess, so it waits to be told.
            if (dir === 'IN' && r.code === 'Delivery') { input.checked = true; }
            var label = document.createElement('label');
            label.htmlFor = id;
            label.textContent = r.label;
            list.appendChild(input);
            list.appendChild(label);
        });
    }

    list.addEventListener('change', function () {
        list.classList.remove('needs-pick');
        syncCost();
    });

    function amountText(form) {
        var qty = form.querySelector('.move-qty').value;
        var unit = form.querySelector('.move-unit');
        return qty + ' ' + (unit ? unit.value : (Number(qty) === 1 ? 'pc' : 'pcs'));
    }

    function open(form, button, dir) {
        var row = form.closest('tr');
        current = { form: form, button: button, dir: dir, row: row };
        var name = row.querySelector('.prod-name').textContent.trim();
        title.textContent = (dir === 'IN' ? 'Stock in ' : 'Stock out ') + amountText(form);
        sub.textContent = name + ' · ' + row.getAttribute('data-stock') + ' on hand';
        buildReasons(dir);
        note.value = '';
        cost.value = '';
        var roll = row.getAttribute('data-roll') === '1';
        var known = row.getAttribute('data-cost');
        costUnit.textContent = roll ? 'per metre' : 'per piece';
        cost.placeholder = known ? '₱' + known + ' now - leave blank to keep' : '₱ optional';
        syncCost();
        go.textContent = dir === 'IN' ? 'Stock in' : 'Stock out';
        go.className = 'btn btn-sm ' + (dir === 'IN' ? 'btn-success' : 'btn-danger');

        pop.hidden = false;
        var r = button.getBoundingClientRect();
        var w = pop.offsetWidth, h = pop.offsetHeight;
        var left = Math.min(Math.max(12, r.right - w), window.innerWidth - w - 12);
        var top = r.bottom + 8 + h > window.innerHeight - 12 ? Math.max(12, r.top - h - 8) : r.bottom + 8;
        pop.style.left = (left + window.scrollX) + 'px';
        pop.style.top = (top + window.scrollY) + 'px';

        var first = list.querySelector('input:checked') || list.querySelector('input');
        if (first) { first.focus(); }
    }

    function close(refocus) {
        if (!current) { return; }
        var qty = current.form.querySelector('.move-qty');
        pop.hidden = true;
        current = null;
        if (refocus && qty) { qty.focus(); }
    }

    function submit() {
        if (!current) { return; }
        var reason = chosen();
        if (!reason) {
            list.classList.add('needs-pick');
            sub.textContent = 'Pick why it is going out.';
            var firstInput = list.querySelector('input');
            if (firstInput) { firstInput.focus(); }
            return;
        }
        var f = current.form;
        f.querySelector('input[name="reason"]').value = reason;
        f.querySelector('input[name="note"]').value = note.value.trim();
        f.querySelector('input[name="unitCost"]').value = costWrap.hidden ? '' : cost.value.trim();
        go.disabled = true;
        var button = current.button;
        current = null;
        f.dataset.confirmed = '1';
        if (f.requestSubmit) { f.requestSubmit(button); }
        else {
            if (button.formAction) { f.action = button.formAction; }
            f.submit();
        }
    }

    // In / Out, and Enter in the amount box (which presses In).
    table.addEventListener('click', function (e) {
        var button = e.target.closest && e.target.closest('button[data-move]');
        if (!button) { return; }
        var form = button.form;
        if (form.dataset.confirmed === '1') { return; } // the real submit
        e.preventDefault();
        var qty = form.querySelector('.move-qty');
        if (!qty.value || !qty.checkValidity() || Number(qty.value) <= 0) {
            qty.setCustomValidity(qty.value ? '' : 'Type how much first.');
            qty.reportValidity();
            qty.setCustomValidity('');
            qty.focus();
            return;
        }
        open(form, button, button.getAttribute('data-move'));
    });

    go.addEventListener('click', submit);
    pop.querySelectorAll('[data-pop-close]').forEach(function (b) {
        b.addEventListener('click', function () { close(true); });
    });
    pop.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') { e.preventDefault(); close(true); }
        else if (e.key === 'Enter' && e.target.tagName !== 'BUTTON') { e.preventDefault(); submit(); }
    });
    document.addEventListener('pointerdown', function (e) {
        if (!current || pop.contains(e.target)) { return; }
        if (e.target.closest && e.target.closest('button[data-move]')) { return; }
        close(false);
    });
})();
