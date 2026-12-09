// スマホのタッチ（とPCのマウス）を、ブラウザから直接読み取る。
// Unity 標準のタッチ入力は WebGL のスマホで複数の指を正しく扱えないことがあるため、
// 指ごとの位置（画面に対する 0〜1 の割合）をここで記録し、C# から毎フレーム読み出す。
//
// ・指が触れるたびに、新しい通し番号を付けて C# に渡す。
//   （ブラウザの指の番号は、離した指と次に触れた指で同じ番号が使い回されることがあり、
//    そのままだと「左のスティックの指」と「右のボタンを押した指」を取り違えてスティックが右へ飛んでいた）
// ・素早いタップでも取りこぼさないよう、離した指は C# が一度読むまで残しておく。
// ・マウスは 1000000 以上の番号で渡す（C# 側でタッチと区別する）。
mergeInto(LibraryManager.library, {
  RG_InitTouch: function () {
    if (window.__rgTouch) return;
    var st = { touches: {}, byIdent: {}, serial: 0, enter: false };
    window.__rgTouch = st;
    var canvas = document.querySelector('#unity-canvas') || Module.canvas;
    function pos(cx, cy) {
      var r = canvas.getBoundingClientRect();
      return { x: (cx - r.left) / r.width, y: 1 - (cy - r.top) / r.height };
    }
    function release(ident) {
      var key = st.byIdent[ident];
      if (key === undefined) return;
      delete st.byIdent[ident];
      var t = st.touches[key];
      if (!t) return;
      if (t.seen) delete st.touches[key];
      else t.dead = true;
    }
    function start(ident, cx, cy, base) {
      release(ident); // 同じ番号の古い指は、ここで離したことにする
      var key = base + (++st.serial);
      st.byIdent[ident] = key;
      var p = pos(cx, cy);
      st.touches[key] = { x: p.x, y: p.y, seen: false, dead: false };
    }
    function move(ident, cx, cy) {
      var key = st.byIdent[ident];
      if (key === undefined) return;
      var t = st.touches[key];
      if (!t || t.dead) return;
      var p = pos(cx, cy);
      t.x = p.x; t.y = p.y;
    }
    var opt = { passive: true, capture: true };
    canvas.addEventListener('touchstart', function (e) {
      for (var i = 0; i < e.changedTouches.length; i++) { var t = e.changedTouches[i]; start('t' + t.identifier, t.clientX, t.clientY, 0); }
    }, opt);
    canvas.addEventListener('touchmove', function (e) {
      for (var i = 0; i < e.changedTouches.length; i++) { var t = e.changedTouches[i]; move('t' + t.identifier, t.clientX, t.clientY); }
    }, opt);
    function end(e) {
      for (var i = 0; i < e.changedTouches.length; i++) release('t' + e.changedTouches[i].identifier);
    }
    canvas.addEventListener('touchend', end, opt);
    canvas.addEventListener('touchcancel', end, opt);
    // 指が離れたのに記録が残る事故を防ぐ（画面外で離した場合など）
    window.addEventListener('touchend', end, opt);
    window.addEventListener('touchcancel', end, opt);
    // マウス（PC）
    canvas.addEventListener('mousedown', function (e) { if (e.button === 0) start('m', e.clientX, e.clientY, 1000000); }, opt);
    window.addEventListener('mousemove', function (e) { move('m', e.clientX, e.clientY); }, opt);
    window.addEventListener('mouseup', function (e) { if (e.button === 0) release('m'); }, opt);
    window.addEventListener('blur', function () { for (var k in st.byIdent) release(k); });
    // Enter キー。日本語入力がオンだと Unity に Enter が届かないことがあるため、キーの位置（code）で受け取る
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

  // buf に [番号, x, y] を指の数だけ書き込み、指の数を返す
  RG_GetTouches: function (buf, max) {
    var st = window.__rgTouch;
    if (!st) return 0;
    var n = 0;
    var base = buf >> 2;
    for (var key in st.touches) {
      if (n >= max) break;
      var t = st.touches[key];
      HEAPF32[base + n * 3] = Number(key);
      HEAPF32[base + n * 3 + 1] = t.x;
      HEAPF32[base + n * 3 + 2] = t.y;
      n++;
      t.seen = true;
    }
    // 離れた指は、一度読んだら消す
    for (var k2 in st.touches) if (st.touches[k2].dead && st.touches[k2].seen) delete st.touches[k2];
    return n;
  }
});
