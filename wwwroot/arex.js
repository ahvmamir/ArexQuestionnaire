const menu = document.querySelector('[data-menu]');
menu?.addEventListener('click', () => {
    const open = document.querySelector('#sidebar').classList.toggle('open');
    menu.setAttribute('aria-expanded', String(open));
});
document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && menu?.getAttribute('aria-expanded') === 'true') {
        document.querySelector('#sidebar').classList.remove('open');
        menu.setAttribute('aria-expanded', 'false');
        menu.focus();
    }
});
document.querySelector('[data-back]')?.addEventListener('click', event => {
    if (document.referrer && new URL(document.referrer).origin === location.origin) {
        event.preventDefault();
        history.back();
    }
});
for (const opener of document.querySelectorAll('[data-dialog]')) {
    if (typeof HTMLDialogElement !== 'undefined') opener.addEventListener('click', () => document.getElementById(opener.dataset.dialog)?.showModal());
}
for (const closer of document.querySelectorAll('[data-close]')) closer.addEventListener('click', () => closer.closest('dialog').close());

const wizard = document.querySelector('#wizard');
if (wizard) {
    const form = wizard.querySelector('form');
    const steps = [...form.querySelectorAll('[data-step]')];
    const next = form.querySelector('[data-next]');
    const prev = form.querySelector('[data-prev]');
    const submit = form.querySelector('[data-submit]');
    form.noValidate = true;
    const review = form.querySelector('[data-review]');
    const bar = wizard.querySelector('.progress');
    let index = 0;
    function show(focus = true) {
        steps.forEach((step, position) => step.hidden = position !== index);
        bar.querySelector('span').textContent = 'مرحلهٔ ' + (index + 1).toLocaleString('fa-IR') + ' از ' + steps.length.toLocaleString('fa-IR');
        bar.querySelector('progress').value = index + 1;
        prev.disabled = index === 0;
        next.hidden = index === steps.length - 1;
        submit.hidden = !next.hidden;
        if (next.hidden) {
            review.replaceChildren();
            steps.slice(0, -1).forEach((step, position) => {
                const item = document.createElement('li');
                const heading = document.createElement('strong');
                heading.textContent = step.querySelector('h2, legend').textContent;
                const text = document.createElement('p');
                const inputs = step.querySelectorAll('input:not([type=radio]), input:checked');
                text.textContent = [...inputs].map(input => position === 0
                    ? input.closest('label').textContent.trim() + ' — ' + input.value
                    : input.closest('label').textContent.trim()).join(' · ');
                const edit = document.createElement('button');
                edit.type = 'button';
                edit.className = 'secondary compact';
                edit.textContent = 'ویرایش';
                edit.setAttribute('aria-label', 'ویرایش ' + heading.textContent);
                decorate(edit, 'edit');
                edit.addEventListener('click', () => { index = position; show(); });
                item.append(heading, text, edit);
                review.append(item);
            });
        }
        if (focus) {
            steps[index].tabIndex = -1;
            steps[index].focus();
        }
    }
    function advance() {
        const invalid = [...steps[index].querySelectorAll('input')].find(input => !input.validity.valid);
        if (invalid) invalid.reportValidity();
        else if (index < steps.length - 1) { index += 1; show(); }
    }
    bar.hidden = false;
    form.querySelector('.step-actions').hidden = false;
    next.addEventListener('click', advance);
    prev.addEventListener('click', () => { if (index > 0) { index -= 1; show(); } });
    form.addEventListener('submit', event => {
        if (index < steps.length - 1) {
            event.preventDefault();
            advance();
            return;
        }
        const invalidStep = steps.findIndex(step => [...step.querySelectorAll('input')].some(input => !input.validity.valid));
        if (invalidStep >= 0) {
            event.preventDefault();
            index = invalidStep;
            show();
            [...steps[index].querySelectorAll('input')].find(input => !input.validity.valid).reportValidity();
        }
    });
    show(false);
}


const iconPaths = {
    plus: 'M12 5v14M5 12h14', edit: 'M4 20h4l12-12-4-4L4 16v4Zm10-14 4 4',
    delete: 'M4 7h16m-14 0 1 13h10l1-13M9 7V4h6v3m-5 4v5m4-5v5',
    save: 'M5 3h12l3 3v15H4V3h1Zm3 0v6h8V3M8 21v-7h8v7',
    back: 'm9 6 6 6-6 6', forward: 'm15 6-6 6 6 6', up: 'm6 15 6-6 6 6', down: 'm6 9 6 6 6-6',
    menu: 'M4 6h16M4 12h16M4 18h16', account: 'M20 21a8 8 0 0 0-16 0M16 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0Z',
    more: 'M12 5h.01M12 12h.01M12 19h.01', report: 'M5 3h10l4 4v14H5zM9 11h6m-6 4h6m-6 3h4',
    list: 'M8 6h12M8 12h12M8 18h12M4 6h.01M4 12h.01M4 18h.01',
    question: 'M12 22A10 10 0 1 0 12 2a10 10 0 0 0 0 20Zm-3-13a3 3 0 1 1 4 2.8c-1 .4-1 1.2-1 2.2m0 3h.01',
    dashboard: 'M3 3h8v8H3zm10 0h8v5h-8zm0 7h8v11h-8zM3 13h8v8H3z',
    people: 'M3 21v-2a5 5 0 0 1 5-5h2a5 5 0 0 1 5 5v2m2-7a4 4 0 0 1 4 4v3M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Zm8-7a3 3 0 0 1 0 6',
    history: 'M4 10a8 8 0 1 1 1 8M4 5v5h5m3-4v6l4 2', filter: 'M3 4h18l-7 8v6l-4 2v-8z',
    close: 'm6 6 12 12M18 6 6 18', export: 'M12 3v12m-5-5 5 5 5-5M4 16v5h16v-5',
    logout: 'M11 4H4v16h7m3-12 4 4-4 4m-5-4h10', send: 'm3 11 18-8-7 18-3-8-8-2zm8 2 10-10',
    lock: 'M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0v3m-4 4v3', sort: 'm8 10 4-4 4 4m-8 4 4 4 4-4'
};
function decorate(element, name) {
    if (element.querySelector(':scope > svg.ui-icon')) return;
    const ns = 'http://www.w3.org/2000/svg';
    const icon = document.createElementNS(ns, 'svg');
    icon.setAttribute('viewBox', '0 0 24 24');
    icon.setAttribute('class', 'ui-icon');
    icon.setAttribute('aria-hidden', 'true');
    const path = document.createElementNS(ns, 'path');
    path.setAttribute('d', iconPaths[name] || iconPaths.save);
    icon.append(path);
    element.prepend(icon);
}
const buttonIcons = new Map([
    ['ورود', 'account'], ['تغییر رمز', 'lock'], ['خروج از حساب', 'logout'], ['ثبت و ارسال دعوت', 'send'],
    ['کارمند جدید', 'plus'], ['افزودن سؤال', 'plus'], ['ویرایش سؤال', 'edit'], ['غیرفعال‌سازی', 'lock'],
    ['فعال‌سازی', 'account'], ['ریست رمز', 'history'], ['صدور دعوت تازه', 'send'], ['اعمال فیلتر', 'filter'],
    ['انصراف', 'close'], ['نمایش نسخه', 'list'], ['خروجی Excel', 'export'], ['خروجی PDF', 'export'],
    ['قبلی', 'back'], ['بعدی', 'forward'], ['انتشار پرسشنامه', 'send']
]);
for (const element of document.querySelectorAll('button, a.button, [data-icon]'))
    decorate(element, element.dataset.icon || buttonIcons.get(element.textContent.trim()));

const collator = new Intl.Collator('fa', { numeric: true, sensitivity: 'base' });
function sortableValue(cell) {
    return (cell?.dataset.sortValue ?? cell?.textContent ?? '').trim().replace(/[۰-۹٠-٩]/g,
        digit => String(digit.charCodeAt(0) - (digit >= '۰' ? 0x06f0 : 0x0660)));
}
function compareCells(first, second) {
    const a = sortableValue(first);
    const b = sortableValue(second);
    const number = /^[+-]?\d+(?:[.٫]\d+)?%?$/;
    const normalize = value => Number(value.replace('٫', '.').replace(/[٪%]/g, ''));
    if (number.test(a.replace('٪', '%')) && number.test(b.replace('٪', '%')))
        return normalize(a) - normalize(b);
    return collator.compare(a, b);
}
for (const table of document.querySelectorAll('.table table')) {
    if (!table.tBodies.length) continue;
    const body = table.tBodies[0];
    const rows = [...body.rows].filter(row => row.cells.length > 1);
    let sorted = null;
    let direction = 0;
    for (const header of table.tHead?.rows[0].cells ?? []) {
        const label = header.textContent.trim();
        if (!label || ['عملیات', 'مشاهده نتیجه'].includes(label)) continue;
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'sort-header';
        button.append(label);
        header.replaceChildren(button);
        decorate(button, 'sort');
        button.addEventListener('click', () => {
            direction = sorted === header ? (direction + 1) % 3 : 1;
            sorted?.removeAttribute('aria-sort');
            sorted = header;
            if (direction) header.setAttribute('aria-sort', direction === 1 ? 'ascending' : 'descending');
            button.querySelector('svg').remove();
            decorate(button, direction === 0 ? 'sort' : direction === 1 ? 'up' : 'down');
            for (const other of table.querySelectorAll('th:not([aria-sort]) button.sort-header')) {
                if (other === button) continue;
                other.querySelector('svg').remove();
                decorate(other, 'sort');
            }
            const column = header.cellIndex;
            body.append(...(direction ? [...rows].sort((a, b) =>
                compareCells(a.cells[column], b.cells[column]) * (direction === 1 ? 1 : -1)) : rows));
        });
    }
}
const questions = document.querySelector('[data-order-questions]');
const order = document.querySelector('#question-order form');
if (questions && order) {
    let source = null;
    function submit(operation, from, to = '') {
        order.elements.namedItem('operation').value = operation;
        order.elements.namedItem('from').value = from;
        order.elements.namedItem('to').value = to;
        order.requestSubmit();
    }
    function clear() {
        questions.querySelector('.drop-target')?.classList.remove('drop-target');
        source = null;
    }
    questions.addEventListener('click', event => {
        const button = event.target.closest('button');
        const row = button?.closest('tr[data-position]');
        if (!row) return;
        if (button.hasAttribute('data-remove')) {
            if (confirm('این سؤال از پیش‌نویس حذف شود؟')) submit('delete', row.dataset.position);
        } else if (button.hasAttribute('data-to')) submit('move', row.dataset.position, button.dataset.to);
    });
    questions.addEventListener('pointerdown', event => {
        const grip = event.target.closest('[data-grip]');
        if (!grip || event.button !== 0 || questions.querySelector('th[aria-sort]')) return;
        event.preventDefault();
        source = grip.closest('tr');
        grip.setPointerCapture(event.pointerId);
    });
    questions.addEventListener('pointermove', event => {
        if (!source) return;
        const row = document.elementFromPoint(event.clientX, event.clientY)?.closest('tr[data-position]');
        questions.querySelector('.drop-target')?.classList.remove('drop-target');
        if (row && row !== source) row.classList.add('drop-target');
    });
    questions.addEventListener('pointerup', event => {
        if (!source) return;
        const row = questions.querySelector('.drop-target');
        if (row) submit('move', source.dataset.position, row.dataset.position);
        clear();
    });
    questions.addEventListener('pointercancel', clear);
}




for (const row of document.querySelectorAll('tr[data-row-href]')) {
    row.addEventListener('click', event => {
        if (event.target.closest('a,button,input,select,textarea,form,dialog,summary,[data-grip]') ||
            window.getSelection()?.toString()) return;
        window.location.assign(row.dataset.rowHref);
    });
    row.addEventListener('keydown', event => {
        if (event.target === row && (event.key === 'Enter' || event.key === ' ')) {
            event.preventDefault();
            window.location.assign(row.dataset.rowHref);
        }
    });
}

const registration = document.querySelector('[data-registration]');
if (registration) {
    const form = registration.querySelector('form');
    const notice = registration.querySelector('[data-registration-notice]');
    const button = form.querySelector('button');
    function inform(message, isError, preview) {
        notice.setAttribute('role', isError ? 'alert' : 'status');
        notice.dataset.tone = isError ? 'error' : 'success';
        notice.textContent = message;
        if (preview) {
            const link = document.createElement('a');
            link.href = preview;
            link.textContent = 'باز کردن فرم آزمایشی';
            notice.append(' ', link);
        }
        notice.hidden = false;
        notice.scrollIntoView({block:'nearest'});
    }
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (button.disabled) return;
        button.disabled = true;
        try {
            const response = await fetch(form.action, {method:'POST', body:new FormData(form), headers:{Accept:'application/json'}});
            const data = await response.json();
            inform(data.message, !response.ok, data.preview);
            if (response.ok) form.reset();
        } catch {
            inform('نتیجهٔ ثبت دریافت نشد. پیش از تلاش دوباره، سوابق ثبت را بررسی کنید.', true);
        } finally {
            button.disabled = false;
        }
    });
}

