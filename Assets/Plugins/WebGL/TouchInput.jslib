// スマホのタッチ（とPCのマウス）を、ブラウザから直接読み取る。
// Unity 標準のタッチ入力は WebGL のスマホで複数の指を正しく扱えないことがあるため、
// 指ごとの位置（画面に対する 0〜1 の割合）をここで記録し、C# から毎フレーム読み出す。
// 素早いタップでも取りこぼさないよう、離した指は C# が一度読むまで残しておく。
// マウスは id = -1 として渡す。
mergeInto(LibraryManager.library, {
  RG_InitTouch: function () {
    if (window.__rgTouch) return;
    var st = { touches: {} };
    window.__rgTouch = st;
    var canvas = document.querySelector('#unity-canvas') || Module.canvas;
    function pos(cx, cy) {
      var r = canvas.getBoundingClientRect();
      return { x: (cx - r.left) / r.width, y: 1 - (cy - r.top) / r.height };
    }
    function down(id, cx, cy) {
      var p = pos(cx, cy);
      var t = st.touches[id];
      if (t && !t.dead) { t.x = p.x; t.y = p.y; }
      else st.touches[id] = { x: p.x, y: p.y, seen: false, dead: false };
    }
    function up(id) {
      var t = st.touches[id];
      if (!t) return;
      if (t.seen) delete st.touches[id];
      else t.dead = true;
    }
    function update(e, isDown) {
      for (var i = 0; i < e.changedTouches.length; i++) {
        var t = e.changedTouches[i];
        if (isDown) down(t.identifier, t.clientX, t.clientY);
        else up(t.identifier);
      }
    }
    var opt = { passive: true, capture: true };
    canvas.addEventListener('touchstart', function (e) { update(e, true); }, opt);
    canvas.addEventListener('touchmove', function (e) { update(e, true); }, opt);
    canvas.addEventListener('touchend', function (e) { update(e, false); }, opt);
    canvas.addEventListener('touchcancel', function (e) { update(e, false); }, opt);
    // 指が離れたのに記録が残る事故を防ぐ（画面外で離した場合など）
    window.addEventListener('touchend', function (e) { update(e, false); }, opt);
    window.addEventListener('touchcancel', function (e) { update(e, false); }, opt);
    // マウス（PC）
    var mouseDown = false;
    canvas.addEventListener('mousedown', function (e) { if (e.button === 0) { mouseDown = true; down(-1, e.clientX, e.clientY); } }, opt);
    window.addEventListener('mousemove', function (e) { if (mouseDown) down(-1, e.clientX, e.clientY); }, opt);
    window.addEventListener('mouseup', function (e) { if (e.button === 0 && mouseDown) { mouseDown = false; up(-1); } }, opt);
    window.addEventListener('blur', function () { st.touches = {}; mouseDown = false; });
    // Enter キー。日本語入力がオンだと Unity に Enter が届かないことがあるため、
    // キーの物理的な位置（code）で直接受け取る
    st.enter = false;
    window.addEventListener('keydown', function (e) {
      if (e.code === 'Enter' || e.code === 'NumpadEnter' || e.key === 'Enter') st.enter = true;
    }, true);
  },

  // Enter が押されていたら1を返して記録を消す
  RG_TakeEnter: function () {
    var st = window.__rgTouch;
    if (!st || !st.enter) return 0;
    st.enter = false;
    return 1;
  },

  // buf に [id, x, y] を指の数だけ書き込み、指の数を返す
  RG_GetTouches: function (buf, max) {
    var st = window.__rgTouch;
    if (!st) return 0;
    var n = 0;
    var base = buf >> 2;
    for (var id in st.touches) {
      if (n >= max) break;
      var t = st.touches[id];
      HEAPF32[base + n * 3] = Number(id);
      HEAPF32[base + n * 3 + 1] = t.x;
      HEAPF32[base + n * 3 + 2] = t.y;
      n++;
      t.seen = true;
    }
    // 離れた指は、一度読んだら消す
    for (var id2 in st.touches) if (st.touches[id2].dead && st.touches[id2].seen) delete st.touches[id2];
    return n;
  }
});
