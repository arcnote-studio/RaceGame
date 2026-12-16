// Unity の標準フォントにない日本語を、端末の共通システムフォントで組む。
// 描画結果は初回だけ Unity に渡し、画面の切り替えや拡縮時に再描画しない。
mergeInto(LibraryManager.library, {
  RG_Caption: function (message, dst, w, h, emphasis) {
    try {
      var canvas = document.createElement('canvas');
      canvas.width = w;
      canvas.height = h;
      var ctx = canvas.getContext('2d');
      if (!ctx) return 0;
      ctx.font = (emphasis ? "900" : "600") + " 34px 'Hiragino Sans', 'Yu Gothic UI', 'Noto Sans JP', 'Noto Sans CJK JP', Meiryo, system-ui, sans-serif";
      if ('letterSpacing' in ctx) ctx.letterSpacing = emphasis === 2 ? '1.5px' : '0.5px';
      ctx.textBaseline = 'middle';
      ctx.fillStyle = 'white';
      var text = UTF8ToString(message);
      var used = Math.min(w, Math.ceil(ctx.measureText(text).width) + 12);
      ctx.translate(6, h * 0.49);
      if (emphasis === 2) ctx.transform(1, 0, -0.105, 1, 0, 0);
      if (emphasis) {
        ctx.lineJoin = 'round';
        ctx.lineWidth = emphasis === 2 ? 1.35 : 0.75;
        ctx.strokeStyle = 'white';
        ctx.strokeText(text, 0, 0, used - 12);
      }
      ctx.fillText(text, 0, 0, used - 12);
      var rgba = ctx.getImageData(0, 0, w, h).data;
      // 色はUnity側で指定する。縮小時に透明な黒が字の縁へにじまないようにする。
      for (var i = 0; i < rgba.length; i += 4) rgba[i] = rgba[i+1] = rgba[i+2] = 255;
      for (var y = 0; y < h; y++) {
        HEAPU8.set(rgba.subarray(y*w*4, (y+1)*w*4), dst + (h-1-y)*w*4);
      }
      return used;
    } catch (e) {
      return 0;
    }
  }
});
