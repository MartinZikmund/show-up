// node inspect-idb.js <url>: lists what the app persisted in IndexedDB (to see where the WASM head keeps showup.db).
const { launch } = require('./browser');
(async () => {
  const [url] = process.argv.slice(2);
  const browser = await launch();
  const page = await (await browser.newContext()).newPage();
  await page.goto(url);
  await page.waitForTimeout(20000);
  console.log(JSON.stringify(await page.evaluate(async () => {
    const dbs = await indexedDB.databases();
    const out = {};
    for (const info of dbs) {
      out[info.name] = await new Promise((resolve) => {
        const open = indexedDB.open(info.name);
        open.onsuccess = () => {
          const db = open.result;
          const stores = [...db.objectStoreNames];
          const result = { version: db.version, stores: {} };
          if (!stores.length) { resolve(result); return; }
          let pending = stores.length;
          for (const s of stores) {
            const store = db.transaction(s).objectStore(s);
            const all = store.getAll(); const keys = store.getAllKeys();
            all.onsuccess = () => keys.onsuccess = () => {
              result.stores[s] = keys.result.map((k, i) => ({ key: k, mode: all.result[i]?.mode, size: all.result[i]?.contents?.length, ts: String(all.result[i]?.timestamp) }));
              if (--pending === 0) resolve(result);
            };
          }
        };
      });
    }
    return out;
  }), null, 1));
  await browser.close();
})();
