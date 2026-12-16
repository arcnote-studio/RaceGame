// WebGLのビルド時に ProjectSetup.PatchIndexHtml がインライン展開する。
function setupMobileViewport(canvas, config) {
  const host = canvas.parentElement;
  const vv = window.visualViewport;
  const orientation = screen.orientation;
  host.className = canvas.className = "unity-mobile";

  // CSSで90度回した時も、Unityの描画先は常に横長。CSSの外接矩形による自動リサイズを止める。
  config.matchWebGLToCanvasSize = false;
  const view = window.__rgViewport = { revision: 0, measure };
  function measure() {
    const visible = vv && vv.width > 0 && vv.height > 0;
    const w = visible ? vv.width : window.innerWidth;
    const h = visible ? vv.height : window.innerHeight;
    if (!(w > 0 && h > 0)) return;
    const x = visible ? vv.pageLeft : window.scrollX;
    const y = visible ? vv.pageTop : window.scrollY;
    const turn = w < h;
    const angle = orientation ? orientation.angle : window.orientation;
    const width = Math.max(w, h), height = Math.min(w, h);
    // 高密度スマホの文字を鮮明にし、大画面ではピクセル総数を制限する。
    const scale = Math.min(window.devicePixelRatio || 1, 2, Math.sqrt(1440000 / (width * height)));
    const rw = Math.round(width * scale), rh = Math.round(height * scale);
    const css = getComputedStyle(host);
    const inset = edge => parseFloat(css.getPropertyValue("--safe-" + edge)) || 0;
    const left = inset("left"), right = inset("right"), top = inset("top"), bottom = inset("bottom");
    // 背景は端まで描き、操作パネルにだけノッチとホームバーの余白を渡す。
    const side = turn ? Math.max(top, bottom) : Math.max(left, right);
    const foot = turn ? left : bottom;
    if (view.angle === angle && view.x === x && view.y === y && view.w === w && view.h === h &&
        view.side === side && view.foot === foot && canvas.width === rw && canvas.height === rh) return;

    host.style.left = x + "px";
    host.style.top = y + "px";
    host.style.width = width + "px";
    host.style.height = height + "px";
    host.style.transform = turn ? "translateX(" + w + "px) rotate(90deg)" : "none";
    if (canvas.width !== rw) canvas.width = rw;
    if (canvas.height !== rh) canvas.height = rh;
    Object.assign(view, {x, y, w, h, turn, angle, side, foot, rw, rh, revision: view.revision + 1});
    if (window.__rgTouch && window.__rgTouch.layout) window.__rgTouch.layout();
  }

  let raf, settle;
  function update() {
    if (!raf) raf = requestAnimationFrame(() => { raf = 0; measure(); });
    // アプリ内ブラウザのバーが動き終わった後、通知なしで変わった寸法も読み直す。
    clearTimeout(settle);
    settle = setTimeout(measure, 320);
  }
  function restore() {
    update();
    setTimeout(update, 650);
  }
  window.addEventListener("resize", update);
  window.addEventListener("orientationchange", restore);
  window.addEventListener("pageshow", restore);
  window.addEventListener("focus", restore);
  document.addEventListener("visibilitychange", restore);
  document.addEventListener("fullscreenchange", restore);
  if (orientation && orientation.addEventListener) orientation.addEventListener("change", restore);
  if (vv) {
    vv.addEventListener("resize", update);
    vv.addEventListener("scroll", update);
  }
  if (window.ResizeObserver) new ResizeObserver(update).observe(document.documentElement);
  measure();
  restore();

  // 全画面の許可が必要なブラウザは最初の操作時だけ試す。拒否や解除後には強制しない。
  async function lockLandscape() {
    canvas.removeEventListener("touchend", lockLandscape);
    canvas.removeEventListener("click", lockLandscape);
    if (!orientation || typeof orientation.lock !== "function") return;
    try {
      if (!document.fullscreenElement && document.fullscreenEnabled &&
          !window.matchMedia("(display-mode: standalone)").matches)
        await document.documentElement.requestFullscreen({navigationUI:"hide"});
      await orientation.lock("landscape");
    } catch (_) {
      // アプリが対応していなくても上の横長表示を保つ。
    }
    restore();
  }
  canvas.addEventListener("touchend", lockLandscape, { passive:true });
  canvas.addEventListener("click", lockLandscape);
}
