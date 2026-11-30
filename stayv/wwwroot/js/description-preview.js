(function () {
    const SENTENCE_SPLIT = /(?<=[.!?])\s+(?=[A-Z0-9])/;
    const BULLET_PREFIX = /^(?:[-*•–—]+|\d+[.)])\s*/;

    function parseDescription(text) {
        if (!text || !text.trim()) {
            return { intro: null, points: [] };
        }

        const lines = text
            .replace(/\r\n/g, '\n')
            .replace(/\r/g, '\n')
            .split('\n')
            .map(l => l.trim())
            .filter(l => l.length > 0);

        if (lines.length === 0) {
            return { intro: null, points: [] };
        }

        let rawIntro;
        let rawPoints;

        if (lines.length >= 2) {
            rawIntro = lines[0];
            rawPoints = lines.slice(1);
        } else {
            const sentences = lines[0]
                .split(SENTENCE_SPLIT)
                .map(s => s.trim())
                .filter(s => s.length > 0);

            if (sentences.length === 0) {
                return { intro: null, points: [] };
            }

            rawIntro = sentences[0];
            rawPoints = sentences.slice(1);
        }

        const trimmedIntro = rawIntro.trim();
        const lastChar = trimmedIntro.charAt(trimmedIntro.length - 1);
        const intro = (lastChar === '.' || lastChar === '!' || lastChar === '?')
            ? trimmedIntro
            : trimmedIntro + '.';

        const points = [];
        for (const p of rawPoints) {
            let cleaned = p.replace(BULLET_PREFIX, '').trim();
            cleaned = cleaned.replace(/\.+$/, '').trim();
            if (cleaned.length > 0) {
                points.push(cleaned);
            }
        }

        return { intro, points };
    }

    function updateFromTextarea(textarea) {
        if (!textarea || textarea.id !== 'rt-description') return;

        const counter = document.getElementById('desc-counter');
        if (counter) {
            counter.textContent = `${textarea.value.length} / 1000`;
        }

        const preview = document.getElementById('desc-preview');
        if (!preview) return;

        const parsed = parseDescription(textarea.value);
        preview.replaceChildren();

        if (!parsed.intro && parsed.points.length === 0) {
            const empty = document.createElement('p');
            empty.className = 'subtext';
            empty.style.fontSize = '13px';
            empty.textContent = 'Add a summary line and features below to preview how guests will see it.';
            preview.appendChild(empty);
            return;
        }

        if (parsed.intro) {
            const p = document.createElement('p');
            p.className = 'desc-preview-intro';
            p.textContent = parsed.intro;
            preview.appendChild(p);
        }

        if (parsed.points.length > 0) {
            const ul = document.createElement('ul');
            ul.className = 'desc-preview-list';
            for (const pt of parsed.points) {
                const li = document.createElement('li');
                li.textContent = '✓ ' + pt;
                ul.appendChild(li);
            }
            preview.appendChild(ul);
        }
    }

    function init() {
        const textarea = document.getElementById('rt-description');
        if (textarea) {
            updateFromTextarea(textarea);
        }
    }

    document.addEventListener('input', function (e) {
        if (e.target && e.target.id === 'rt-description') {
            updateFromTextarea(e.target);
        }
    });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }

    if (typeof Blazor !== 'undefined' && Blazor.addEventListener) {
        Blazor.addEventListener('enhancedload', init);
    }
})();

