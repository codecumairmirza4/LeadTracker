(() => {
    const root = document.documentElement;
    try {
        root.dataset.theme = localStorage.getItem("leadtrack-theme") || "light";
    } catch { root.dataset.theme = "light"; }
    document.addEventListener("click", event => {
        if (event.target.closest("[data-open-enquiry]"))
            document.querySelector("[data-enquiry-dialog]")?.showModal();
        if (event.target.closest("[data-close-enquiry]"))
            document.querySelector("[data-enquiry-dialog]")?.close();
        const theme = event.target.closest("[data-toggle-theme]");
        if (theme) {
            root.dataset.theme = root.dataset.theme === "dark" ? "light" : "dark";
            try { localStorage.setItem("leadtrack-theme", root.dataset.theme); } catch { }
        }
        const demo = event.target.closest("[data-demo]");
        if (demo) {
            document.querySelector('input[name="email"]').value = demo.dataset.demo + "@leadtrack.demo";
            document.querySelector('input[name="password"]').value = "LeadTrack!2026";
            document.querySelector('button[type="submit"]').focus();
        }
        document.querySelectorAll(".topbar details[open]").forEach(menu => {
            if (!menu.contains(event.target) || event.target.closest("a")) menu.open = false;
        });
    });
    document.addEventListener("DOMContentLoaded", () => {
        document.querySelector('[data-enquiry-dialog][data-result="true"]')?.showModal();
    });
    window.leadTrackDownload = (filename, csv) => {
        const url = URL.createObjectURL(new Blob([csv], {type: "text/csv;charset=utf-8"}));
        const link = document.createElement("a");
        link.href = url;
        link.download = filename;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    };
})();
