// スマホのタッチを、ブラウザから直接読み取る。
// Unity 標準のタッチ入力は WebGL のスマホで複数の指を正しく扱えないことがあるため、
// 指ごとの位置（画面に対する 0〜1 の割合）をここで記録し、C# から毎フレーム読み出す。
mergeInto(LibraryManager.library, {
  RG_InitTouch: function () {
    if (window.__rgTouch) return;
    var st = { touches: {} };
    window.__rgTouch = st;
    var canvas = document.querySelector('#unity-canvas') || Module.canvas;
    function update(e, down) {
      var r = canvas.getBoundingClientRect();
      for (var i = 0; i < e.changedTouches.length; i++) {
        var t = e.changedTouches[i];
        if (down) {
          st.touches[t.identifier] = {
            x: (t.clientX - r.left) / r.width,
            y: 1 - (t.clientY - r.top) / r.height
          };
        } else {
          delete st.touches[t.identifier];
        }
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
    window.addEventListener('blur', function () { st.touches = {}; });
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
    }
    return n;
  }
});
