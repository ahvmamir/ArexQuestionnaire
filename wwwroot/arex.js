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
    const bar = wizard.querySelector('.progress');
    let index = 0;
    function show(focus = true) {
        steps.forEach((step, position) => step.hidden = position !== index);
        bar.querySelector('span').textContent = 'مرحلهٔ ' + (index + 1).toLocaleString('fa-IR') + ' از ' + steps.length.toLocaleString('fa-IR');
        bar.querySelector('progress').value = index + 1;
        prev.disabled = index === 0;
        next.hidden = index === steps.length - 1;
        submit.hidden = !next.hidden;
        if (focus) {
            steps[index].tabIndex = -1;
            steps[index].focus();
        }
    }
    function advance() {
        const invalid = [...steps[index].querySelectorAll('input, select')].find(input => !input.validity.valid);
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
        const invalidStep = steps.findIndex(step => [...step.querySelectorAll('input, select')].some(input => !input.validity.valid));
        if (invalidStep >= 0) {
            event.preventDefault();
            index = invalidStep;
            show();
            [...steps[index].querySelectorAll('input, select')].find(input => !input.validity.valid).reportValidity();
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
    'check-circle': 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM8 12l3 3 5-6',
    telegram: 'M21.7 3.4 18.4 20c-.2 1-.9 1.2-1.7.7l-4.9-3.6-2.4 2.3c-.3.3-.5.5-1 .5l.4-5 9.2-8.3c.4-.4-.1-.6-.6-.3L6 13.5l-4.9-1.6c-1.1-.3-1.1-1.1.2-1.6L20.5 2.9c.9-.3 1.5.2 1.2.5Z',
    clipboard: 'M8 5H5v16h14V5h-3M9 3h6v4H9zM8 11h.01m3 0h5m-8 4h.01m3 0h5',
    list: 'M8 6h12M8 12h12M8 18h12M4 6h.01M4 12h.01M4 18h.01',
    question: 'M12 22A10 10 0 1 0 12 2a10 10 0 0 0 0 20Zm-3-13a3 3 0 1 1 4 2.8c-1 .4-1 1.2-1 2.2m0 3h.01',
    dashboard: 'M3 3h8v8H3zm10 0h8v5h-8zm0 7h8v11h-8zM3 13h8v8H3z',
    people: 'M3 21v-2a5 5 0 0 1 5-5h2a5 5 0 0 1 5 5v2m2-7a4 4 0 0 1 4 4v3M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Zm8-7a3 3 0 0 1 0 6',
    history: 'M4 10a8 8 0 1 1 1 8M4 5v5h5m3-4v6l4 2', filter: 'M3 4h18l-7 8v6l-4 2v-8z',
    close: 'm6 6 12 12M18 6 6 18', export: 'M12 3v12m-5-5 5 5 5-5M4 16v5h16v-5',
    logout: 'M11 4H4v16h7m3-12 4 4-4 4m-5-4h10', send: 'm3 11 18-8-7 18-3-8-8-2zm8 2 10-10',
    book: 'M12 6c-3-3-7-3-10-2v14c3-1 7-1 10 2 3-3 7-3 10-2V4c-3-1-7-1-10 2Zm0 0v14',
    devices: 'M13 16H2m2 0V6a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v1m-3 3h7v10h-7zm3.5 7h.01',
    clock: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM12 6v6l4 2',
    chart: 'M3 3v18h18M7 15l4-4 3 2 6-7m-4 0h4v4',
    target: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0Zm-5 0a5 5 0 1 1-10 0 5 5 0 0 1 10 0Zm-5 0h.01',
    wallet: 'M4 5h14a2 2 0 0 1 2 2v3M4 5a2 2 0 0 0 0 4h16v11H5a3 3 0 0 1-3-3V7m18 6h-4a2 2 0 0 0 0 4h4m-4-2h.01',
    calendar: 'M4 5h16v16H4zm0 5h16M8 3v4m8-4v4m-8 7h.01m4 0h.01m4 0h.01M8 17h.01m4 0h.01',
    graduation: 'm2 9 10-5 10 5-10 5L2 9Zm4 2v6c3 3 9 3 12 0v-6m4-2v7',
    briefcase: 'M3 7h18v13H3zM8 7V4h8v3M3 12c5 3 13 3 18 0m-9 1v3',
    sms: 'M5 4h14a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2h-8l-5 3v-3H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2Zm3 7h.01m4 0h.01m4 0h.01',
    phone: 'M7 3H5a2 2 0 0 0-2 2c0 8.8 7.2 16 16 16a2 2 0 0 0 2-2v-2l-5-2-2 2a12 12 0 0 1-7-7l2-2-2-5Z',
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
    ['فعال‌سازی', 'account'], ['ریست رمز', 'history'], ['صدور دعوتنامه مجدد', 'sms'], ['اعمال فیلتر', 'filter'],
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

const smsCopyNotice = document.querySelector('[data-sms-copy-notice]');
for (const button of document.querySelectorAll('[data-sms-copy]')) {
    button.addEventListener('click', async () => {
        try {
            await navigator.clipboard.writeText(button.dataset.smsCopy);
            smsCopyNotice.textContent = 'گزارش پیامک کپی شد.';
        } catch {
            smsCopyNotice.textContent = 'امکان کپی گزارش پیامک فراهم نیست.';
        }
    });
}

const registration = document.querySelector('[data-registration]');
if (registration) {
    const form = registration.querySelector('form');
    const notice = registration.querySelector('[data-registration-notice]');
    const button = form.querySelector('button');
    const fields = [...form.querySelectorAll('input:not([type=hidden])')];
    form.addEventListener('keydown', event => {
        if (event.key !== 'Enter' || event.isComposing || !fields.includes(event.target)) return;
        event.preventDefault();
        if (event.repeat || button.disabled || !event.target.reportValidity()) return;
        const next = fields[fields.indexOf(event.target) + 1];
        if (next) next.focus();
        else form.requestSubmit(button);
    });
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
            if (response.ok) {
                form.reset();
                fields[0].focus({preventScroll: true});
            }
        } catch {
            inform('نتیجهٔ ثبت دریافت نشد. پیش از تلاش دوباره، سوابق ثبت را بررسی کنید.', true);
        } finally {
            button.disabled = false;
        }
    });
}

