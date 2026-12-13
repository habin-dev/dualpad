// Renders every icon file from tools/icons/dualpad.svg. Needs Playwright (Chromium):
//   cd tests/e2e && npm install && cd ../.. && NODE_PATH=tests/e2e/node_modules node tools/icons/render.js
// Outputs (committed, so a normal build does not need this script):
//   src/DualPad.Host/DualPad.ico              exe, installer and windows (rounded, transparent corners)
//   src/DualPad.Host/Resources/tray-*.png     tray icon base, one per DPI size (status dot is drawn on top)
//   src/DualPad.Core/wwwroot/icon-180/512.png iPad home screen (square: iPadOS rounds the corners itself)
//   docs/images/*.png                         README, profile pictures, GitHub social preview
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const root = path.resolve(__dirname, '..', '..');
const rounded = fs.readFileSync(path.join(__dirname, 'dualpad.svg'), 'utf8');
const square = rounded.replace(/(<rect id="background"[^>]*?) rx="\d+"/, '$1');

async function png(page, svg, size) {
  await page.setViewportSize({ width: size, height: size });
  await page.setContent(`<style>html,body{margin:0;background:transparent}svg{width:${size}px;height:${size}px;display:block}</style>${svg}`);
  return page.screenshot({ omitBackground: true, clip: { x: 0, y: 0, width: size, height: size } });
}

// Raw RGBA pixels of the SVG at one size (for the classic BMP entries of the .ico).
async function rgba(page, svg, size) {
  await page.setContent('<canvas></canvas>');
  return Buffer.from(await page.evaluate(async ({ svg, size }) => {
    const img = new Image();
    img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg.replace('<svg ', `<svg width="${size}" height="${size}" `));
    await img.decode();
    const c = document.querySelector('canvas'); c.width = c.height = size;
    const g = c.getContext('2d'); g.drawImage(img, 0, 0, size, size);
    return Array.from(g.getImageData(0, 0, size, size).data);
  }, { svg, size }));
}

// 32-bit BMP (DIB) icon entry: BITMAPINFOHEADER, BGRA rows bottom-up, then the 1-bit AND mask.
function dib(size, pixels) {
  const head = Buffer.alloc(40);
  head.writeUInt32LE(40, 0); head.writeInt32LE(size, 4); head.writeInt32LE(size * 2, 8);
  head.writeUInt16LE(1, 12); head.writeUInt16LE(32, 14);
  const xor = Buffer.alloc(size * size * 4);
  const maskStride = Math.ceil(size / 32) * 4;
  const and = Buffer.alloc(maskStride * size);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const s = (y * size + x) * 4, d = ((size - 1 - y) * size + x) * 4;
      xor[d] = pixels[s + 2]; xor[d + 1] = pixels[s + 1]; xor[d + 2] = pixels[s]; xor[d + 3] = pixels[s + 3];
      if (pixels[s + 3] === 0) and[(size - 1 - y) * maskStride + (x >> 3)] |= 0x80 >> (x & 7);
    }
  }
  return Buffer.concat([head, xor, and]);
}

// ICO: BMP entries for the small sizes (what every Windows tool expects), PNG for 256 px.
function ico(images) {
  const header = Buffer.alloc(6 + 16 * images.length);
  header.writeUInt16LE(0, 0); header.writeUInt16LE(1, 2); header.writeUInt16LE(images.length, 4);
  let offset = header.length;
  images.forEach(({ size, data }, i) => {
    const e = 6 + 16 * i;
    header.writeUInt8(size >= 256 ? 0 : size, e); header.writeUInt8(size >= 256 ? 0 : size, e + 1);
    header.writeUInt16LE(1, e + 4); header.writeUInt16LE(32, e + 6);
    header.writeUInt32LE(data.length, e + 8); header.writeUInt32LE(offset, e + 12);
    offset += data.length;
  });
  return Buffer.concat([header, ...images.map(i => i.data)]);
}

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ deviceScaleFactor: 1 });
  const write = (rel, data) => { fs.writeFileSync(path.join(root, rel), data); console.log('wrote', rel); };

  const sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
  const images = [];
  for (const size of sizes)
    images.push({ size, data: size >= 256 ? await png(page, rounded, size) : dib(size, await rgba(page, rounded, size)) });
  for (const size of [16, 20, 24, 32, 40, 48])
    write(`src/DualPad.Host/Resources/tray-${size}.png`, await png(page, rounded, size));
  write('src/DualPad.Host/DualPad.ico', ico(images));

  write('src/DualPad.Core/wwwroot/icon-180.png', await png(page, square, 180));
  write('src/DualPad.Core/wwwroot/icon-512.png', await png(page, square, 512));
  write('docs/images/dualpad-icon-256.png', await png(page, rounded, 256));
  write('docs/images/dualpad-profile-512.png', await png(page, square, 512));

  await page.setViewportSize({ width: 1280, height: 640 });
  await page.setContent(`<style>body{margin:0;width:1280px;height:640px;display:flex;align-items:center;gap:56px;padding:0 110px;box-sizing:border-box;
    background:linear-gradient(135deg,#0b1220,#16213e);font-family:"Segoe UI",system-ui,sans-serif;color:#fff}
    svg{width:300px;height:300px;flex:none}h1{font-size:104px;margin:0;letter-spacing:-2px}p{font-size:38px;margin:14px 0 0;color:#a9c4ff;line-height:1.3}</style>
    ${rounded}<div><h1>DualPad</h1><p>Use your iPad as a second monitor<br>for Windows. Free and open source.</p></div>`);
  write('docs/images/social-preview.png', await page.screenshot({ clip: { x: 0, y: 0, width: 1280, height: 640 } }));
  await browser.close();
})();
