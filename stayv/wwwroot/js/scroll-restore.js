(() => {
    const STACK_KEY = 'stayvia:navStack';
    const PRESERVE_KEY = 'stayvia:preserveScroll';

    function currentUrl() {
        return location.pathname + location.search;
    }

    function readStack() {
        try {
            return JSON.parse(sessionStorage.getItem(STACK_KEY) || '[]');
        } catch {
            return [];
        }
    }

    function writeStack(stack) {
        try {
            sessionStorage.setItem(STACK_KEY, JSON.stringify(stack.slice(-15)));
        } catch { }
    }

    function setPreserve(y) {
        try {
            sessionStorage.setItem(PRESERVE_KEY, JSON.stringify({
                path: location.pathname,
                y: y
            }));
        } catch { }
    }

    function popPreserve() {
        try {
            const raw = sessionStorage.getItem(PRESERVE_KEY);
            sessionStorage.removeItem(PRESERVE_KEY);
            return raw ? JSON.parse(raw) : null;
        } catch {
            return null;
        }
    }

    let pendingBackScrollY = null;

    // Track clicks on links
    document.addEventListener('click', (e) => {
        const link = e.target.closest('a[href]');
        if (!link) return;
        if (link.target && link.target !== '_self') return;
        if (link.hasAttribute('download')) return;

        let target;
        try {
            target = new URL(link.href, location.href);
        } catch {
            return;
        }
        if (target.origin !== location.origin) return;

        const targetUrl = target.pathname + target.search;
        const curUrl = currentUrl();

        // Same-page filter/chip/tab link: preserve current scroll position
        if (target.pathname === location.pathname && targetUrl !== curUrl) {
            setPreserve(window.scrollY);
            return;
        }

        if (targetUrl === curUrl) return;

        // Check if user is clicking a "Back to ..." link to the previous page
        const stack = readStack();
        const prev = stack.length > 0 ? stack[stack.length - 1] : null;
        if (prev && prev.url === targetUrl) {
            pendingBackScrollY = prev.scrollY;
            stack.pop();
            writeStack(stack);
        } else {
            stack.push({ url: curUrl, scrollY: window.scrollY });
            writeStack(stack);
            pendingBackScrollY = null;
        }
    }, true);

    // Track GET form submissions (FilterBar, RoomSearchBar, sort-form)
    document.addEventListener('submit', (e) => {
        const form = e.target;
        if (!form || (form.method || 'get').toLowerCase() !== 'get') return;

        let actionUrl;
        try {
            actionUrl = new URL(form.getAttribute('action') || location.href, location.href);
        } catch {
            return;
        }

        if (actionUrl.pathname === location.pathname) {
            setPreserve(window.scrollY);
        }
    }, true);

    // Track onchange="this.form.submit()" (e.g. sort dropdown)
    document.addEventListener('change', (e) => {
        const el = e.target;
        if (!el || !el.form) return;
        if ((el.form.method || 'get').toLowerCase() !== 'get') return;
        const actionUrl = new URL(el.form.getAttribute('action') || location.href, location.href);
        if (actionUrl.pathname === location.pathname) {
            setPreserve(window.scrollY);
        }
    }, true);

    // Browser Back/Forward button
    window.addEventListener('popstate', () => {
        const stack = readStack();
        const curUrl = currentUrl();
        const idx = stack.map(s => s.url).lastIndexOf(curUrl);
        if (idx !== -1) {
            pendingBackScrollY = stack[idx].scrollY;
            writeStack(stack.slice(0, idx));
        }
    });

    function applyScrollRestore() {
        const preserve = popPreserve();
        if (preserve && preserve.path === location.pathname) {
            requestAnimationFrame(() => window.scrollTo({ top: preserve.y, behavior: 'instant' }));
            return;
        }

        if (pendingBackScrollY !== null) {
            const y = pendingBackScrollY;
            pendingBackScrollY = null;
            requestAnimationFrame(() => window.scrollTo({ top: y, behavior: 'instant' }));
        }
    }

    if (window.Blazor && typeof Blazor.addEventListener === 'function') {
        Blazor.addEventListener('enhancedload', applyScrollRestore);
    }
    window.addEventListener('pageshow', applyScrollRestore);
})();

