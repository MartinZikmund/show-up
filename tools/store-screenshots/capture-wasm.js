// node capture-wasm.js --site <published wwwroot dir | http://url> --db <seeded showup.db> [--out <dir>] [--langs en,cs] [--sizes phone,desktop]
// Headless Chromium against the WebAssembly head. Output: <out>/<lang>/<size>/NN-name.png. See docs/store-screenshots.md.
const fs = require('fs');
const http = require('http');
const path = require('path');
const { launch } = require('./browser');
const { injectDatabase } = require('./inject');

// calendar: a point inside the calendar's own scroller. pad: the drawing square of the cross moment (x, y, side).
const SIZES = {
  phone: { width: 390, height: 844, calendar: [195, 650], pad: [60, 148, 270] },
  desktop: { width: 1280, height: 800, calendar: [900, 500], pad: [460, 110, 360] },
};
const LOCALES = { en: 'en-US', cs: 'cs-CZ' };
const repoRoot = path.resolve(__dirname, '..', '..');

const args = Object.fromEntries(process.argv.slice(2).reduce((acc, a, i, all) => (a.startsWith('--') ? [...acc, [a.slice(2), all[i + 1]]] : acc), []));
const site = args.site;
const dbPath = args.db;
const outDir = path.resolve(args.out || path.join(repoRoot, 'store', 'screenshots'));
const langs = (args.langs || 'en,cs').split(',');
const sizes = (args.sizes || 'phone,desktop').split(',');
const bootMs = +(args.boot || 15000);
if (!site || !dbPath) {
  console.error('usage: node capture-wasm.js --site <dir|url> --db <showup.db> [--out dir] [--langs en,cs] [--sizes phone,desktop]');
  process.exit(2);
}

const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript', '.wasm': 'application/wasm', '.json': 'application/json', '.css': 'text/css', '.png': 'image/png', '.jpg': 'image/jpeg', '.svg': 'image/svg+xml', '.woff2': 'font/woff2', '.ttf': 'font/ttf', '.ico': 'image/x-icon', '.webmanifest': 'application/manifest+json' };

// The published site is static: serve it ourselves so the script needs nothing but node.
function serve(dir) {
  const server = http.createServer((req, res) => {
    const file = path.join(dir, decodeURIComponent(new URL(req.url, 'http://x').pathname));
    const target = fs.existsSync(file) && fs.statSync(file).isFile() ? file : path.join(dir, 'index.html');
    res.writeHead(200, { 'Content-Type': MIME[path.extname(target)] || 'application/octet-stream' });
    fs.createReadStream(target).pipe(res);
  });
  return new Promise((resolve) => server.listen(0, '127.0.0.1', () => resolve({ server, origin: `http://127.0.0.1:${server.address().port}` })));
}

// Button and tab captions come from the app's own resources, so the script follows a rename or a new language.
function strings(lang) {
  const xml = fs.readFileSync(path.join(repoRoot, 'src', 'ShowUp', 'Strings', lang, 'Resources.resw'), 'utf8');
  const map = {};
  for (const m of xml.matchAll(/<data name="([^"]+)"[^>]*>\s*<value>([\s\S]*?)<\/value>/g)) {
    map[m[1]] = m[2].replace(/&#(\d+);/g, (_, n) => String.fromCharCode(+n)).replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>');
  }
  return map;
}

// The app draws to a canvas; its accessibility layer (uno-semantics-root) mirrors every control with a label and a rectangle.
async function enableSemantics(page) {
  await page.evaluate(() => document.getElementById('uno-enable-accessibility').click());
  await page.waitForFunction(() => document.querySelectorAll('#uno-semantics-root button').length > 3, null, { timeout: 15000 });
}

async function find(page, text, prefix) {
  return page.evaluate(([text, prefix]) => {
    const hits = [...document.querySelectorAll('#uno-semantics-root *')].filter((e) => {
      const r = e.getBoundingClientRect();
      const label = e.getAttribute('aria-label') || '';
      const matches = prefix ? label.startsWith(text) : label === text || ((e.children.length === 0 || /^(BUTTON|INPUT)$/.test(e.tagName)) && e.textContent.trim() === text);
      return r.width > 0 && r.height > 0 && matches;
    });
    // The last clickable match: on desktop "Back" exists twice, the title bar arrow first and the page's own link after it.
    const best = hits.filter((e) => e.tagName === 'BUTTON' || e.tagName === 'INPUT' || e.getAttribute('role') === 'radio').pop() || hits[0];
    if (!best) { return null; }
    const r = best.getBoundingClientRect();
    return { x: r.x + r.width / 2, y: r.y + r.height / 2 };
  }, [text, prefix]);
}

// Waits for a control to show up and hold still (a click during a page transition is lost), and returns its centre.
async function waitFor(page, text, prefix = false) {
  let box = null;
  let still = false;
  for (let i = 0; i < 40 && !still; i++) {
    const next = await find(page, text, prefix);
    still = !!next && !!box && next.x === box.x && next.y === box.y;
    box = next;
    if (!still) { await page.waitForTimeout(250); }
  }
  if (!still) {
    const seen = await page.evaluate(() => [...document.querySelectorAll('#uno-semantics-root *')].map((e) => e.getAttribute('aria-label') || (e.children.length ? '' : e.textContent.trim())).filter(Boolean));
    throw new Error(`Nothing on screen reads "${text}". On screen: ${seen.join(' | ')}`);
  }
  return box;
}

async function tap(page, text, prefix = false) {
  const box = await waitFor(page, text, prefix);
  await page.mouse.move(box.x, box.y);
  await page.waitForTimeout(250);
  await page.mouse.click(box.x, box.y);
}

async function capture(browser, origin, lang, sizeName) {
  const size = SIZES[sizeName];
  const t = strings(lang);
  const dir = path.join(outDir, lang, sizeName);
  fs.mkdirSync(dir, { recursive: true });
  const ctx = await browser.newContext({ viewport: size, deviceScaleFactor: 1, locale: LOCALES[lang], timezoneId: 'UTC', colorScheme: 'light' });
  const page = await ctx.newPage();
  page.on('pageerror', (e) => console.log(`  PAGEERROR ${e.message}`));
  await injectDatabase(page, origin, dbPath);
  await page.goto(origin + '/');
  await page.waitForTimeout(bootMs);
  await enableSemantics(page);

  const save = async (name) => {
    await page.screenshot({ path: path.join(dir, `${name}.png`) });
    console.log(`  ${lang}/${sizeName}/${name}.png`);
  };
  const shot = async (name) => {
    // Park the pointer in the empty top-right corner so no tooltip or hover state ends up in the picture.
    // Uno leaves the nav pane's "Close Navigation" tooltip open on desktop; hovering its button and leaving dismisses it.
    if (sizeName === 'desktop') {
      await page.mouse.move(24, 64);
      await page.waitForTimeout(500);
    }
    await page.mouse.move(size.width - 40, 400, { steps: 5 });
    await page.mouse.move(size.width - 3, 3, { steps: 5 });
    await page.waitForTimeout(1200);
    await save(name);
  };
  const scrollAt = async (x, y, dy) => {
    await page.mouse.move(x, y);
    await page.mouse.wheel(0, dy);
  };

  await tap(page, t.Calendar);
  await shot('01-today');
  // Twice: the first jump stops short of the top while the list re-estimates its height.
  await scrollAt(...size.calendar, -3000);
  await page.waitForTimeout(1000);
  await scrollAt(...size.calendar, -3000);
  await shot('02-calendar');
  await tap(page, t.Programs);
  await shot('04-programs');
  await tap(page, t.History);
  await tap(page, t.Statistics);
  await waitFor(page, t.StatsWeeksHeader);
  await shot('05-statistics');
  await tap(page, t.Back);
  await tap(page, t.Achievements);
  await waitFor(page, t.Achievement_FirstCross_Title, true);
  await shot('06-achievements');

  // The one mutating step goes last: it crosses today's session.
  await tap(page, t.Calendar);
  await page.waitForTimeout(2000);
  await tap(page, t.TodayCrossOffFormat.split('{0}')[0], true);
  // Strokes made before the pad is up are lost, which leaves half an X.
  await waitFor(page, t.DrawPadName);
  await page.waitForTimeout(800);
  // Two quick strokes in the drawing square: an X in the user's own hand.
  const [px, py, side] = size.pad;
  const at = (fx, fy) => [px + side * fx, py + side * fy];
  for (const [from, to] of [[[0.2, 0.2], [0.8, 0.82]], [[0.8, 0.2], [0.2, 0.8]]]) {
    await page.mouse.move(...at(...from));
    await page.mouse.down();
    await page.mouse.move(...at(...to), { steps: 12 });
    await page.mouse.up();
    await page.waitForTimeout(150);
  }
  // Cancel goes away once the X counts; the caption fades in, and two seconds later the overlay closes itself.
  await page.mouse.move(size.width - 3, 3);
  for (let i = 0; i < 100 && await find(page, t.Cancel); i++) { await page.waitForTimeout(100); }
  await page.waitForTimeout(+(args.crossMs || 700));
  await save('03-cross-moment');
  if (!await find(page, t.CrossMomentName)) {
    throw new Error('The cross moment closed before the picture was taken. Lower --crossMs.');
  }
  await ctx.close();
}

(async () => {
  let origin = site;
  let server;
  if (!/^https?:/.test(site)) {
    ({ server, origin } = await serve(path.resolve(site)));
  }
  const browser = await launch();
  try {
    for (const lang of langs) {
      for (const size of sizes) {
        console.log(`${lang} ${size}`);
        await capture(browser, origin, lang, size);
      }
    }
  } finally {
    await browser.close();
    server?.close();
  }
})();
