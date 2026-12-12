const fs = require('fs');

// IDBFS keeps the whole file system in IndexedDB '/local' (store FILE_DATA, key = path). The app reads showup.db from there,
// so writing the seeded file under that key before the app boots makes it the app's database. See docs/store-screenshots.md.
async function injectDatabase(page, origin, dbPath) {
  const bytes = [...fs.readFileSync(dbPath)];
  await page.goto(origin + '/favicon.ico');
  await page.evaluate(async (bytes) => {
    await new Promise((resolve, reject) => {
      const open = indexedDB.open('/local', 21);
      open.onupgradeneeded = () => {
        const store = open.result.createObjectStore('FILE_DATA');
        store.createIndex('timestamp', 'timestamp', { unique: false });
      };
      open.onerror = () => reject(open.error);
      open.onsuccess = () => {
        const db = open.result;
        const tx = db.transaction('FILE_DATA', 'readwrite');
        const store = tx.objectStore('FILE_DATA');
        store.put({ timestamp: new Date(), mode: 16877 }, '/local');
        store.put({ timestamp: new Date(), mode: 33188, contents: new Uint8Array(bytes) }, '/local/showup.db');
        tx.oncomplete = () => { db.close(); resolve(); };
        tx.onerror = () => reject(tx.error);
      };
    });
  }, bytes);
}

module.exports = { injectDatabase };
