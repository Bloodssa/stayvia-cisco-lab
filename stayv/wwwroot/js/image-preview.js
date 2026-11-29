(() => {
    const MAX_BYTES = 5 * 1024 * 1024;
    const DEFAULT_MAX_FILES = 10;
    const ALLOWED_TYPES = new Set(["image/jpeg", "image/png", "image/webp"]);
    const ALLOWED_EXTS = new Set([".jpg", ".jpeg", ".png", ".webp"]);

    const storeStates = new WeakMap();
    const containerUrls = new WeakMap();

    function getState(store) {
        let state = storeStates.get(store);
        if (!state) {
            state = { files: [] };
            storeStates.set(store, state);
        }
        return state;
    }

    function revokeUrls(container) {
        const urls = containerUrls.get(container);
        if (urls) {
            urls.forEach((u) => URL.revokeObjectURL(u));
            containerUrls.delete(container);
        }
    }

    function formatSize(bytes) {
        if (bytes < 1024) return `${bytes} B`;
        if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(0)} KB`;
        return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
    }

    function hasAllowedExtension(name) {
        const idx = name.lastIndexOf(".");
        if (idx < 0) return false;
        return ALLOWED_EXTS.has(name.slice(idx).toLowerCase());
    }

    function isDuplicate(existing, candidate) {
        return existing.some(
            (f) => f.name === candidate.name && f.size === candidate.size && f.lastModified === candidate.lastModified
        );
    }

    function syncStoreInput(store, files) {
        try {
            const dt = new DataTransfer();
            files.forEach((f) => dt.items.add(f));
            store.files = dt.files;
            return true;
        } catch {
            return false;
        }
    }

    function renderErrors(errorsEl, messages) {
        if (!errorsEl) return;
        errorsEl.innerHTML = "";
        if (messages.length === 0) {
            errorsEl.hidden = true;
            return;
        }
        errorsEl.hidden = false;
        messages.forEach((msg) => {
            const line = document.createElement("div");
            line.textContent = msg;
            errorsEl.appendChild(line);
        });
    }

    function updateCounter(store, state) {
        const counterId = store.getAttribute("data-counter");
        const counterEl = counterId ? document.getElementById(counterId) : null;
        const maxFiles = parseInt(store.getAttribute("data-max") || `${DEFAULT_MAX_FILES}`, 10) || DEFAULT_MAX_FILES;
        const existingCount = parseInt(store.getAttribute("data-existing-count") || "0", 10) || 0;
        const totalUsed = existingCount + state.files.length;

        if (counterEl) {
            counterEl.textContent = `${state.files.length} selected · ${totalUsed} of ${maxFiles} slots used`;
        }

        const noteId = store.getAttribute("data-bar-note");
        const noteEl = noteId ? document.getElementById(noteId) : null;
        if (noteEl) {
            noteEl.textContent = state.files.length > 0
                ? "Unsaved photos are uploaded when you save."
                : "";
        }
    }

    function renderPreviews(store) {
        const previewId = store.getAttribute("data-preview");
        if (!previewId) return;
        const container = document.getElementById(previewId);
        if (!container) return;

        const state = getState(store);
        const existingCount = parseInt(store.getAttribute("data-existing-count") || "0", 10) || 0;

        revokeUrls(container);
        container.innerHTML = "";
        updateCounter(store, state);

        if (state.files.length === 0) return;

        const head = document.createElement("div");
        head.className = "upload-preview-head";

        const label = document.createElement("span");
        label.className = "subtext";
        label.textContent = `${state.files.length} new photo(s) ready to upload`;

        const clearBtn = document.createElement("button");
        clearBtn.type = "button";
        clearBtn.className = "upload-clear-btn";
        clearBtn.textContent = "Clear all new photos";
        clearBtn.addEventListener("click", () => {
            state.files = [];
            syncStoreInput(store, state.files);
            renderErrors(document.getElementById(store.getAttribute("data-errors") || ""), []);
            renderPreviews(store);
        });

        head.appendChild(label);
        head.appendChild(clearBtn);
        container.appendChild(head);

        const grid = document.createElement("div");
        grid.className = "upload-preview-grid";
        const urls = [];

        state.files.forEach((file, index) => {
            const card = document.createElement("div");
            card.className = "upload-preview-card";

            const media = document.createElement("div");
            media.className = "upload-preview-media";

            const url = URL.createObjectURL(file);
            urls.push(url);

            const img = document.createElement("img");
            img.src = url;
            img.alt = file.name;
            media.appendChild(img);

            const tags = document.createElement("div");
            tags.className = "upload-tag-stack";

            const newTag = document.createElement("span");
            newTag.className = "upload-new-tag";
            newTag.textContent = "New";
            tags.appendChild(newTag);

            if (index === 0 && existingCount === 0) {
                const primaryTag = document.createElement("span");
                primaryTag.className = "upload-primary-tag";
                primaryTag.textContent = "Will be primary";
                tags.appendChild(primaryTag);
            }

            media.appendChild(tags);

            const removeBtn = document.createElement("button");
            removeBtn.type = "button";
            removeBtn.className = "upload-remove-btn";
            removeBtn.setAttribute("aria-label", `Remove ${file.name}`);
            removeBtn.innerHTML = '<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M18 6 6 18"/><path d="m6 6 12 12"/></svg>';
            removeBtn.addEventListener("click", () => {
                state.files.splice(index, 1);
                syncStoreInput(store, state.files);
                renderPreviews(store);
            });
            media.appendChild(removeBtn);

            const meta = document.createElement("div");
            meta.className = "upload-preview-meta";

            const nameEl = document.createElement("span");
            nameEl.className = "upload-preview-name";
            nameEl.textContent = file.name;

            const sizeEl = document.createElement("span");
            sizeEl.className = "upload-preview-size";
            sizeEl.textContent = formatSize(file.size);

            meta.appendChild(nameEl);
            meta.appendChild(sizeEl);

            card.appendChild(media);
            card.appendChild(meta);
            grid.appendChild(card);
        });

        containerUrls.set(container, urls);
        container.appendChild(grid);
    }

    function addFiles(picker, incomingFiles) {
        const storeId = picker.getAttribute("data-photo-picker");
        const store = storeId ? document.getElementById(storeId) : null;
        if (!(store instanceof HTMLInputElement)) return;

        const state = getState(store);
        const maxFiles = parseInt(store.getAttribute("data-max") || `${DEFAULT_MAX_FILES}`, 10) || DEFAULT_MAX_FILES;
        const existingCount = parseInt(store.getAttribute("data-existing-count") || "0", 10) || 0;
        const errorsEl = document.getElementById(store.getAttribute("data-errors") || "");
        const errorMessages = [];

        // Fallback if DataTransfer assignment isn't supported
        let supportsDataTransfer = true;
        try {
            new DataTransfer();
        } catch {
            supportsDataTransfer = false;
        }

        if (!supportsDataTransfer) {
            state.files = Array.from(incomingFiles).slice(0, Math.max(0, maxFiles - existingCount));
            renderPreviews(store);
            return;
        }

        for (const file of incomingFiles) {
            const isValidType = ALLOWED_TYPES.has(file.type) || hasAllowedExtension(file.name);
            if (!isValidType) {
                errorMessages.push(`${file.name} — not a supported type (use JPG, PNG, or WEBP).`);
                continue;
            }
            if (file.size <= 0 || file.size > MAX_BYTES) {
                errorMessages.push(`${file.name} — larger than 5 MB.`);
                continue;
            }
            if (isDuplicate(state.files, file)) {
                continue;
            }
            const remaining = maxFiles - existingCount - state.files.length;
            if (remaining <= 0) {
                const canAddMore = Math.max(0, maxFiles - existingCount);
                if (!errorMessages.some((m) => m.includes("max"))) {
                    errorMessages.push(
                        canAddMore === 0
                            ? `This room already has ${maxFiles} photos (max ${maxFiles} per room).`
                            : `You can add ${canAddMore} more photo(s) (max ${maxFiles} per room).`
                    );
                }
                continue;
            }
            state.files.push(file);
        }

        syncStoreInput(store, state.files);
        picker.value = "";
        renderErrors(errorsEl, errorMessages);
        renderPreviews(store);
    }

    function initSummaryEnhancements() {
        const numInput = document.getElementById("rm-number");
        const numTarget = document.getElementById("summary-room-number");
        if (numInput instanceof HTMLInputElement && numTarget) {
            const syncNum = () => {
                const v = numInput.value.trim();
                numTarget.textContent = v ? `Room ${v}` : "New room";
            };
            if (!numInput.dataset.boundSummary) {
                numInput.addEventListener("input", syncNum);
                numInput.dataset.boundSummary = "1";
            }
        }

        const typeSelect = document.getElementById("rm-type");
        const typeTarget = document.getElementById("summary-room-type");
        const metaTarget = document.getElementById("summary-room-meta");
        if (typeSelect instanceof HTMLSelectElement && typeTarget && metaTarget) {
            const syncType = () => {
                const opt = typeSelect.options[typeSelect.selectedIndex];
                if (!opt) return;
                if (opt.dataset.name) typeTarget.textContent = opt.dataset.name;
                if (opt.dataset.meta) metaTarget.textContent = opt.dataset.meta;
            };
            if (!typeSelect.dataset.boundSummary) {
                typeSelect.addEventListener("change", syncType);
                typeSelect.dataset.boundSummary = "1";
            }
        }
    }

    function initAll() {
        document.querySelectorAll("input[data-photo-store]").forEach((store) => {
            const state = getState(store);
            updateCounter(store, state);
        });
        initSummaryEnhancements();
    }

    document.addEventListener("change", (event) => {
        const target = event.target;
        if (target instanceof HTMLInputElement && target.type === "file" && target.hasAttribute("data-photo-picker")) {
            addFiles(target, Array.from(target.files || []));
        }
    });

    document.addEventListener("dragover", (event) => {
        const dropzone = event.target instanceof Element ? event.target.closest(".upload-dropzone") : null;
        if (dropzone) {
            event.preventDefault();
            dropzone.classList.add("is-dragover");
        }
    });

    document.addEventListener("dragleave", (event) => {
        const dropzone = event.target instanceof Element ? event.target.closest(".upload-dropzone") : null;
        if (dropzone && (!event.relatedTarget || !dropzone.contains(event.relatedTarget))) {
            dropzone.classList.remove("is-dragover");
        }
    });

    document.addEventListener("drop", (event) => {
        const dropzone = event.target instanceof Element ? event.target.closest(".upload-dropzone") : null;
        if (!dropzone) return;
        event.preventDefault();
        dropzone.classList.remove("is-dragover");
        const picker = dropzone.querySelector("input[data-photo-picker]");
        if (picker instanceof HTMLInputElement && event.dataTransfer?.files?.length) {
            addFiles(picker, Array.from(event.dataTransfer.files));
        }
    });

    document.addEventListener("DOMContentLoaded", initAll);
    if (window.Blazor && typeof window.Blazor.addEventListener === "function") {
        window.Blazor.addEventListener("enhancedload", initAll);
    }
})();
