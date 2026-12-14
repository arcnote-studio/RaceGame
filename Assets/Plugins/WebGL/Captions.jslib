// Unity の標準フォントにない日本語を、端末の共通システムフォントで組む。
// 描画結果は初回だけ Unity に渡し、画面の切り替えや拡縮時に再描画しない。
mergeInto(LibraryManager.library, {
  RG_Caption: function (message, dst, w, h) {
    try {
      var canvas = document.createElement('canvas');
      canvas.width = w;
      canvas.height = h;
      var ctx = canvas.getContext('2d');
      if (!ctx) return 0;
      ctx.font = "700 34px system-ui, 'Hiragino Sans', 'Yu Gothic UI', 'Noto Sans CJK JP', sans-serif";
      ctx.textBaseline = 'middle';
      ctx.fillStyle = 'white';
      var text = UTF8ToString(message);
      var used = Math.min(w, Math.ceil(ctx.measureText(text).width) + 6);
      ctx.fillText(text, 3, h * 0.49, used - 6);
      var rgba = ctx.getImageData(0, 0, w, h).data;
      for (var y = 0; y < h; y++) {
        HEAPU8.set(rgba.subarray(y*w*4, (y+1)*w*4), dst + (h-1-y)*w*4);
      }
      return used;
    } catch (e) {
      return 0;
    }
  }
});
