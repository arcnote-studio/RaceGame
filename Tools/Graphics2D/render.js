// Render SVG / HTML (incl. Canvas drawing) to PNG with a transparent background.
// Usage: node Tools/Graphics2D/render.js <in.svg|in.html> <out.png> [width] [height] [scale]
// Example: node Tools/Graphics2D/render.js icon.svg icon.png 256 256 2   -> 512x512 PNG
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');
(async () => {
  const [inp, out, w = '512', h = '512', sc = '1'] = process.argv.slice(2);
  if (!inp || !out) { console.error('usage: render.js in out [w] [h] [scale]'); process.exit(1); }
  const W = +w, H = +h;
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: W, height: H }, deviceScaleFactor: +sc });
  const src = fs.readFileSync(inp, 'utf8');
  const html = inp.endsWith('.svg')
    ? `<html><body style="margin:0;background:transparent">${src.replace('<svg', `<svg width="${W}" height="${H}"`)}</body></html>`
    : src;
  await page.setContent(html, { waitUntil: 'load' });
  await page.evaluate(() => window.__ready || true);
  await page.screenshot({ path: out, omitBackground: true, clip: { x: 0, y: 0, width: W, height: H } });
  await browser.close();
  console.log('[render]', out, `${W * +sc}x${H * +sc}`);
})();
