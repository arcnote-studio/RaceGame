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
  // Unity が所有する Web Audio を共有。画面を離れてフレームが止まっても
  // 「中断した」事実は次のフレームまで残す。リトライごとにリスナーを増やさない。
  RG_AudioStatus__deps: ['$WEBAudio'],
  RG_AudioStatus: function () {
    var ctx = WEBAudio.audioContext;
    if (!ctx) return 0;
    var a = Module['raceAudio'];
    if (!a) {
      a = Module['raceAudio'] = { away: document.hidden, interrupted: false, active: ctx.state === 'running' };
      function away() { a.away = true; a.interrupted = true; }
      function back() { a.away = document.hidden; }
      function visible() { if (document.hidden) away(); else back(); }
      function state() {
        if (ctx.state === 'running') a.active = true;
        else if (a.active) a.interrupted = true;
      }
      // 再開はユーザーの入力イベント内でリクエストする。新しい音源は作らない。
      function unlock() {
        back();
        if (!a.away && ctx.state !== 'running' && ctx.state !== 'closed')
          ctx.resume().catch(function () {});
      }
      window.addEventListener('blur',away);
      window.addEventListener('focus',back);
      window.addEventListener('pagehide',away);
      window.addEventListener('pageshow',back);
      document.addEventListener('visibilitychange',visible);
      ctx.addEventListener('statechange',state);
      var inputs = ['pointerdown','touchend','keydown'];
      inputs.forEach(function (key) { window.addEventListener(key,unlock,true); });
      Module.deinitializers.push(function () {
        window.removeEventListener('blur',away);
        window.removeEventListener('focus',back);
        window.removeEventListener('pagehide',away);
        window.removeEventListener('pageshow',back);
        document.removeEventListener('visibilitychange',visible);
        ctx.removeEventListener('statechange',state);
        inputs.forEach(function (key) { window.removeEventListener(key,unlock,true); });
      });
    }
    var status = (a.away || document.hidden || ctx.state !== 'running' ? 1 : 0) | (a.interrupted ? 2 : 0);
    a.interrupted = false;
    return status;
  },

  // 重い描画の直後にまとめて届くタップも、イベントの発生時刻で判定する。
  RG_GridTapGuard: function (ms) {
    window.__rgTouch.gridGuard = performance.now() + ms;
  },

  RG_InitTouch: function () {
    if (window.__rgTouch) return;
    var st = { touches: {}, byIdent: {}, serial: 0, enter: false };
    window.__rgTouch = st;
    var canvas = document.querySelector('#unity-canvas') || Module.canvas;
    // 画面回転中は CSS の表示領域と Unity の描画バッファが別々のフレームで変わる。
    // 以前の領域の押下と新しい領域の解放を組み合わせない。回転後の最初の押下は残す。
    var view = window.__rgViewport;
    if (view) view.measure(); // 読み込み中にアプリのバーが動いた場合も開始時に取り直す。
    var rect, angle;
    function layout() {
      // モバイルの pageX/Y と表示領域の原点は同じページ座標。縦持ち時は描画と逆向きに変換する。
      var r = view ? { left:view.x, top:view.y, width:view.w, height:view.h } : canvas.getBoundingClientRect();
      var next = view ? view.revision :
        (window.screen && window.screen.orientation ? window.screen.orientation.angle : window.orientation);
      if (rect && (angle !== next || rect.left !== r.left || rect.top !== r.top ||
                   rect.width !== r.width || rect.height !== r.height)) {
        clear();
        st.resized = true;
      }
      rect = r;
      st.landscape = view ? view.rw > view.rh : r.width > r.height;
      angle = next;
      return r.width > 0 && r.height > 0;
    }
    function pos(cx, cy) {
      var x = (cx - rect.left) / rect.width, y = (cy - rect.top) / rect.height;
      return view && view.turn ? {x:y, y:x} : {x:x, y:1-y};
    }
    function xOf(e) { return view ? e.pageX : e.clientX; }
    function yOf(e) { return view ? e.pageY : e.clientY; }
    layout();
    st.layout = layout;
    if (!view) {
      window.addEventListener('resize', layout);
      window.addEventListener('orientationchange', layout);
      if (window.visualViewport) window.visualViewport.addEventListener('resize', layout);
    }
    function release(ident, cx, cy, cancel) {
      if (!cancel && !layout()) return;
      var key = st.byIdent[ident];
      if (key === undefined) return;
      delete st.byIdent[ident];
      var t = st.touches[key];
      if (!t) return;
      if (cancel) { delete st.touches[key]; return; }
      var p = pos(cx, cy);
      t.x = p.x; t.y = p.y;
      t.dead = true;
    }
    function start(ident, cx, cy, base, time) {
      if (st.gridGuard) {
        var down = time > 1e12 ? time - performance.timeOrigin : time;
        if ((down || performance.now()) < st.gridGuard) return;
        st.gridGuard = 0;
      }
      if (view) view.measure(); // resize 通知よりも先に届いた最初のタップ
      if (!layout()) return;
      release(ident, cx, cy, true); // 古い指を確定せずに破棄
      var key = base + (++st.serial);
      st.byIdent[ident] = key;
      var p = pos(cx, cy);
      st.touches[key] = { x: p.x, y: p.y, startX: p.x, startY: p.y, seen: false, dead: false };
    }
    function move(ident, cx, cy) {
      if (st.byIdent[ident] === undefined || !layout()) return;
      var key = st.byIdent[ident];
      if (key === undefined) return;
      var t = st.touches[key];
      if (!t || t.dead) return;
      var p = pos(cx, cy);
      t.x = p.x; t.y = p.y;
    }
    var opt = { passive: true, capture: true };
    canvas.addEventListener('touchstart', function (e) {
      for (var i = 0; i < e.changedTouches.length; i++) { var t = e.changedTouches[i]; start('t' + t.identifier, xOf(t), yOf(t), 0, e.timeStamp); }
    }, opt);
    canvas.addEventListener('touchmove', function (e) {
      for (var i = 0; i < e.changedTouches.length; i++) { var t = e.changedTouches[i]; move('t' + t.identifier, xOf(t), yOf(t)); }
    }, opt);
    function end(e) {
      for (var i = 0; i < e.changedTouches.length; i++) {
        var t = e.changedTouches[i];
        release('t' + t.identifier, xOf(t), yOf(t), e.type === 'touchcancel');
      }
    }
    // 指が画面外へ出た場合も解放する。
    window.addEventListener('touchend', end, opt);
    window.addEventListener('touchcancel', end, opt);

    // タッチ後の互換マウスイベントは同じタップの二重入力になる。
    // タッチは上の経路で扱い、ここでは実際のマウスとペンだけを受け取る。
    var pointer = !!window.PointerEvent;
    function mouse(e) {
      return e.pointerType !== 'touch' && !(e.sourceCapabilities && e.sourceCapabilities.firesTouchEvents);
    }
    canvas.addEventListener(pointer ? 'pointerdown' : 'mousedown', function (e) {
      if (e.button === 0 && mouse(e)) start('m', xOf(e), yOf(e), 1000000, e.timeStamp);
    }, opt);
    window.addEventListener(pointer ? 'pointermove' : 'mousemove', function (e) {
      if (mouse(e)) move('m', xOf(e), yOf(e));
    }, opt);
    function mouseUp(e) {
      if (mouse(e) && (e.button === 0 || e.type === 'pointercancel'))
        release('m', xOf(e), yOf(e), e.type === 'pointercancel');
    }
    window.addEventListener(pointer ? 'pointerup' : 'mouseup', mouseUp, opt);
    window.addEventListener('pointercancel', mouseUp, opt);
    function clear() { st.touches = {}; st.byIdent = {}; st.enter = false; }
    window.addEventListener('blur', clear);
    window.addEventListener('pagehide', clear);
    document.addEventListener('visibilitychange', function () { if (document.hidden) clear(); });
    // Enter キー。日本語入力がオンだと Unity に Enter が届かないことがあるため、キーの位置（code）で受け取る
    window.addEventListener('keydown', function (e) {
      if (e.repeat) return;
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

  // 1フレーム内で終わったタップでも押下と解放の両座標を渡す。
  // [番号, 押下X, 押下Y, 現在X, 現在Y, 状態ビット (1=押下、2=解放)]
  RG_GetTouches: function (buf, max, screenW, screenH) {
    var st = window.__rgTouch;
    if (!st) return 0;
    // タッチ領域の末尾2要素は、画面端の安全余白（描画ピクセル）。
    var view = window.__rgViewport;
    var inset = (buf >> 2) + max * 6;
    HEAPF32[inset] = view ? view.side * view.rw / Math.max(view.w,view.h) : 0;
    HEAPF32[inset+1] = view ? view.foot * view.rh / Math.min(view.w,view.h) : 0;
    // 横向き同士でもアプリのバーによって高さが変わる。描画サイズが一致するまで新しいタップを保持。
    var pending = st.resized;
    if (!pending) for (var id in st.touches) { pending = true; break; }
    if (pending) {
      var mismatch = view ? screenW !== view.rw || screenH !== view.rh :
        screenW && screenH && (screenW > screenH) !== st.landscape;
      if (!st.layout() || mismatch) {
        var reset = st.resized;
        st.resized = false;
        return reset ? -1 : 0;
      }
    }
    var n = 0;
    var base = buf >> 2;
    for (var key in st.touches) {
      if (n >= max) break;
      var t = st.touches[key];
      var offset = base + n * 6;
      HEAPF32[offset] = Number(key);
      HEAPF32[offset + 1] = t.startX;
      HEAPF32[offset + 2] = t.startY;
      HEAPF32[offset + 3] = t.x;
      HEAPF32[offset + 4] = t.y;
      HEAPF32[offset + 5] = (t.seen ? 0 : 1) | (t.dead ? 2 : 0);
      n++;
      t.seen = true;
    }
    // 離れた指は、一度読んだら消す
    for (var k2 in st.touches) if (st.touches[k2].dead && st.touches[k2].seen) delete st.touches[k2];
    if (!st.resized) return n;
    st.resized = false;
    return ~n;
  }
});
