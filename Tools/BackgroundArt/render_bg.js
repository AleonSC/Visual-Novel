// Renders one SVG background to PNG at its own size (1920 x 1080).
//   node render_bg.js in.svg out.png
const fs = require('fs');
const { chromium } = require('playwright');
(async () => {
  const [inFile, outFile] = process.argv.slice(2);
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, deviceScaleFactor: 1 });
  await page.setContent(`<html><body style="margin:0">${fs.readFileSync(inFile, 'utf8')}</body></html>`);
  await page.locator('svg').screenshot({ path: outFile });
  await browser.close();
  console.log('rendered', outFile);
})();
