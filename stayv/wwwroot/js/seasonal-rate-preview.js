(() => {
    const DAYS = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    function formatMoney(amount) {
        return "₱" + amount.toLocaleString("en-PH", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    function updateDateSummary(form) {
        const startEl = form.querySelector("#sr-start");
        const endEl = form.querySelector("#sr-end");
        const infoEl = form.querySelector("#sr-date-info");
        if (!startEl || !endEl || !infoEl) return;

        const startVal = startEl.value;
        const endVal = endEl.value;
        if (!startVal || !endVal) {
            infoEl.textContent = "";
            return;
        }

        const s = new Date(startVal + "T00:00:00");
        const e = new Date(endVal + "T00:00:00");
        if (isNaN(s.getTime()) || isNaN(e.getTime()) || e < s) {
            infoEl.textContent = "End date must be on or after start date.";
            return;
        }

        const nights = Math.round((e.getTime() - s.getTime()) / 86400000) + 1;
        const endDay = DAYS[e.getDay()];
        infoEl.textContent = `${nights} night(s) · ends on a ${endDay}`;
    }

    function getMultiplier(form) {
        const dirEl = form.querySelector('input[name="Form.Direction"]:checked');
        const pctEl = form.querySelector("#sr-pct");
        if (!pctEl) return 1;
        const dir = dirEl ? dirEl.value : "increase";
        const pct = parseFloat(pctEl.value || "0") || 0;

        pctEl.max = dir === "discount" ? "90" : "400";
        const mult = dir === "discount" ? 1 - pct / 100 : 1 + pct / 100;
        return Math.max(0.10, Math.min(5.00, Math.round(mult * 100) / 100));
    }

    function getSelectedRoomTypes(form) {
        const checks = Array.from(form.querySelectorAll('input[name="Form.SelectedRoomTypeIds"]:checked'));
        if (checks.length > 0) {
            return checks.map((c) => ({
                name: c.getAttribute("data-rt-name") || "",
                weekday: parseFloat(c.getAttribute("data-weekday") || "0"),
                weekend: parseFloat(c.getAttribute("data-weekend") || "0")
            }));
        }

        const select = form.querySelector("#sr-rt-single");
        if (select instanceof HTMLSelectElement && select.selectedOptions.length > 0) {
            const opt = select.selectedOptions[0];
            return [{
                name: opt.getAttribute("data-rt-name") || opt.textContent || "",
                weekday: parseFloat(opt.getAttribute("data-weekday") || "0"),
                weekend: parseFloat(opt.getAttribute("data-weekend") || "0")
            }];
        }

        return [];
    }

    function updatePreview(form) {
        const listEl = form.querySelector("#sr-preview-list");
        if (!listEl) return;

        const mult = getMultiplier(form);
        const types = getSelectedRoomTypes(form);
        listEl.innerHTML = "";

        if (types.length === 0) {
            const empty = document.createElement("div");
            empty.className = "subtext";
            empty.textContent = "Select at least one room type to preview adjusted rates.";
            listEl.appendChild(empty);
            return;
        }

        types.forEach((rt) => {
            const newW = Math.round(rt.weekday * mult * 100) / 100;
            const newE = Math.round(rt.weekend * mult * 100) / 100;

            const row = document.createElement("div");
            row.className = "price-preview-row";

            const nameSpan = document.createElement("strong");
            nameSpan.textContent = rt.name;

            const ratesSpan = document.createElement("span");
            ratesSpan.textContent = `Weekday ${formatMoney(rt.weekday)} → ${formatMoney(newW)} · Weekend ${formatMoney(rt.weekend)} → ${formatMoney(newE)}`;

            row.appendChild(nameSpan);
            row.appendChild(ratesSpan);
            listEl.appendChild(row);
        });
    }

    function refreshAll() {
        const form = document.getElementById("seasonal-rate-form");
        if (!form) return;
        updateDateSummary(form);
        updatePreview(form);
    }

    document.addEventListener("change", (event) => {
        const target = event.target;
        if (!(target instanceof HTMLElement)) return;
        const form = target.closest("#seasonal-rate-form");
        if (!form) return;

        if (target.id === "sr-select-all" && target instanceof HTMLInputElement) {
            form.querySelectorAll('input[name="Form.SelectedRoomTypeIds"]').forEach((cb) => {
                if (cb instanceof HTMLInputElement) cb.checked = target.checked;
            });
        }

        updateDateSummary(form);
        updatePreview(form);
    });

    document.addEventListener("input", (event) => {
        const target = event.target;
        if (!(target instanceof HTMLElement)) return;
        const form = target.closest("#seasonal-rate-form");
        if (!form) return;
        updateDateSummary(form);
        updatePreview(form);
    });

    document.addEventListener("DOMContentLoaded", refreshAll);
    if (window.Blazor && typeof window.Blazor.addEventListener === "function") {
        window.Blazor.addEventListener("enhancedload", refreshAll);
    }
})();

