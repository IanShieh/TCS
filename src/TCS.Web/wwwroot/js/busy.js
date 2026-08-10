// 全站共用「作業中」遮罩(匯出優化 spec 2026-08-10 §1):Busy.show() / Busy.hide()。
// 全螢幕半透明遮罩 + spinner,z-index 高於 Bootstrap modal(1055),擋住所有滑鼠操作。
(function () {
    let overlay = null;

    function ensureOverlay() {
        if (overlay) return overlay;
        overlay = document.createElement('div');
        overlay.style.cssText =
            'position:fixed;inset:0;z-index:2000;display:none;' +
            'flex-direction:column;align-items:center;justify-content:center;' +
            'gap:.75rem;background:rgba(0,0,0,.45);color:#fff;';
        const spinner = document.createElement('div');
        spinner.className = 'spinner-border';
        spinner.setAttribute('role', 'status');
        const text = document.createElement('div');
        text.textContent = '作業中，請稍候…';
        overlay.appendChild(spinner);
        overlay.appendChild(text);
        document.body.appendChild(overlay);
        return overlay;
    }

    window.Busy = {
        show() { ensureOverlay().style.display = 'flex'; },
        hide() { if (overlay) overlay.style.display = 'none'; }
    };
})();
