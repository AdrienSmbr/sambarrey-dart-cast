// Capture un ou plusieurs états d'un écran : node capture.js <url> <sortie.png> [clics CSS ou text=… …] [--phone] [--light]
const { chromium } = require('playwright');
(async () => {
  const args = process.argv.slice(2);
  const flags = args.filter(a => a.startsWith('--'));
  const [url, out, ...clicks] = args.filter(a => !a.startsWith('--'));
  const browser = await chromium.launch();
  const page = await browser.newPage({
    viewport: flags.includes('--phone') ? { width: 390, height: 844 } : { width: 1024, height: 768 },
    colorScheme: flags.includes('--light') ? 'light' : 'dark',
  });
  page.on('console', m => { if (m.type() === 'error') console.log('console:', m.text()); });
  page.on('pageerror', e => console.log('erreur:', e.message));
  await page.goto(url);
  await page.waitForSelector('.app', { timeout: 8000 });
  await page.waitForTimeout(400);
  for (const c of clicks) { await page.click(c, { timeout: 4000 }); await page.waitForTimeout(250); }
  await page.screenshot({ path: out });
  await browser.close();
})().catch(e => { console.error(e.message); process.exit(1); });
