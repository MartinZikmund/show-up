const { chromium } = require('playwright-core');
const fs = require('fs');
const path = require('path');

// Playwright's own browser if it is installed for this version (npx playwright install chromium-headless-shell),
// otherwise whichever headless shell is already in the shared ms-playwright cache.
function launch() {
  const override = process.env.CHROMIUM_PATH;
  if (override) {
    return chromium.launch({ headless: true, executablePath: override });
  }
  if (fs.existsSync(chromium.executablePath())) {
    return chromium.launch({ headless: true });
  }
  const cache = process.env.PLAYWRIGHT_BROWSERS_PATH
    || (process.platform === 'win32' ? path.join(process.env.LOCALAPPDATA, 'ms-playwright')
      : process.platform === 'darwin' ? path.join(process.env.HOME, 'Library/Caches/ms-playwright')
        : path.join(process.env.HOME, '.cache/ms-playwright'));
  const shell = fs.readdirSync(cache).filter((d) => d.startsWith('chromium_headless_shell-')).sort().pop();
  if (!shell) {
    throw new Error('No Chromium found. Run: npx playwright install chromium-headless-shell');
  }
  const dir = path.join(cache, shell);
  const exe = fs.readdirSync(dir, { recursive: true }).find((f) => /headless_shell(\.exe)?$/.test(f));
  return chromium.launch({ headless: true, executablePath: path.join(dir, exe) });
}

module.exports = { launch };
