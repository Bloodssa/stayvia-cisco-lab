// Room gallery: swap the main photo instantly when a thumbnail or arrow is clicked.
// Uses capture phase so Blazor enhanced navigation never handles these clicks.
(() => {
    const thumbsOf = (g) => [...g.querySelectorAll('[data-rg-thumb]')];
    const currentOf = (g) => Number(g.dataset.index) || 0;

    function show(gallery, index) {
        const thumbs = thumbsOf(gallery);
        if (thumbs.length === 0) return;

        const n = ((index % thumbs.length) + thumbs.length) % thumbs.length;
        const thumb = thumbs[n];
        const main = gallery.querySelector('[data-rg-main]');
        if (main) {
            main.src = thumb.dataset.full;
            main.alt = thumb.dataset.alt || '';
        }

        thumbs.forEach((t, i) => {
            t.classList.toggle('is-active', i === n);
            if (i === n) t.setAttribute('aria-current', 'true');
            else t.removeAttribute('aria-current');
        });

        const count = gallery.querySelector('[data-rg-count]');
        if (count) count.textContent = `${n + 1} / ${thumbs.length}`;

        const prev = gallery.querySelector('[data-rg-prev]');
        const next = gallery.querySelector('[data-rg-next]');
        if (prev) prev.href = thumbs[(n - 1 + thumbs.length) % thumbs.length].href;
        if (next) next.href = thumbs[(n + 1) % thumbs.length].href;

        gallery.dataset.index = String(n);
        thumb.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'smooth' });

        const url = new URL(window.location.href);
        url.searchParams.set('img', String(n + 1));
        history.replaceState(history.state, '', url);

        const preload = thumbs[(n + 1) % thumbs.length];
        if (preload) {
            const img = new Image();
            img.src = preload.dataset.full;
        }
    }

    document.addEventListener('click', (e) => {
        const el = e.target.closest('[data-rg-thumb], [data-rg-prev], [data-rg-next]');
        if (!el) return;
        const gallery = el.closest('[data-room-gallery]');
        if (!gallery) return;
        e.preventDefault();
        e.stopPropagation();

        if (el.hasAttribute('data-rg-thumb')) show(gallery, Number(el.dataset.rgThumb));
        else if (el.hasAttribute('data-rg-prev')) show(gallery, currentOf(gallery) - 1);
        else show(gallery, currentOf(gallery) + 1);
    }, true);

    document.addEventListener('keydown', (e) => {
        const gallery = e.target.closest && e.target.closest('[data-room-gallery]');
        if (!gallery) return;
        if (e.key === 'ArrowLeft') { e.preventDefault(); show(gallery, currentOf(gallery) - 1); }
        if (e.key === 'ArrowRight') { e.preventDefault(); show(gallery, currentOf(gallery) + 1); }
    });
})();

