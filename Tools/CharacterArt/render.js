// Renders every SVG in <inDir> to a transparent PNG in <outDir> (2x: 1224 x 1960).
//   node render.js <inDir> <outDir> [scale]
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

(async () => {
  const [inDir, outDir, scaleArg] = process.argv.slice(2);
  const scale = Number(scaleArg || 2);
  fs.mkdirSync(outDir, { recursive: true });
  const browser = await chromium.launch();
  const files = fs.readdirSync(inDir).filter(f => f.endsWith('.svg')).sort();
  const worker = async () => {
    const page = await browser.newPage({ viewport: { width: 612, height: 980 }, deviceScaleFactor: scale });
    for (let f; (f = files.shift());) {
      const svg = fs.readFileSync(path.join(inDir, f), 'utf8');
      await page.setContent(`<html><body style="margin:0;background:transparent">${svg}</body></html>`);
      await page.locator('svg').screenshot({ path: path.join(outDir, f.replace('.svg', '.png')), omitBackground: true });
    }
  };
  await Promise.all(Array.from({ length: 4 }, worker));
  await browser.close();
  console.log('rendered to', outDir);
})();
