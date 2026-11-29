// Keyboard navigation for the full-screen RoomGallery viewer (works progressively; links work without JS)
document.addEventListener('keydown', (e) => {
    const viewer = document.querySelector('.gallery-viewer');
    if (!viewer) return;

    if (e.key === 'Escape') {
        const close = viewer.querySelector('[data-gallery-close]');
        if (close) {
            e.preventDefault();
            close.click();
        }
    } else if (e.key === 'ArrowLeft') {
        const prev = viewer.querySelector('[data-gallery-prev]');
        if (prev) {
            e.preventDefault();
            prev.click();
        }
    } else if (e.key === 'ArrowRight') {
        const next = viewer.querySelector('[data-gallery-next]');
        if (next) {
            e.preventDefault();
            next.click();
        }
    }
});

