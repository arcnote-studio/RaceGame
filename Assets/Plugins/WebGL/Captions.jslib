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
      ctx.font = 'bold 40px system-ui, sans-serif';
      ctx.textBaseline = 'middle';
      ctx.fillStyle = 'white';
      ctx.fillText(UTF8ToString(message), 2, h * 0.5, w - 4);
      var rgba = ctx.getImageData(0, 0, w, h).data;
      for (var y = 0; y < h; y++) {
        HEAPU8.set(rgba.subarray(y*w*4, (y+1)*w*4), dst + (h-1-y)*w*4);
      }
      return 1;
    } catch (e) {
      return 0;
    }
  }
});
