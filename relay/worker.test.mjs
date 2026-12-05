// node relay/worker.test.mjs — checks the destination allow-list without Cloudflare.
import assert from "node:assert";
import fs from "node:fs";
const src = fs.readFileSync(new URL("./gozar-telegram-worker.js", import.meta.url), "utf8")
  .replace(/^import .*$/m, "").replace("export default", "const worker =") + "\nexport { isTelegramIp };";
const mod = await import("data:text/javascript," + encodeURIComponent(src));
const ok = ["149.154.167.51", "149.154.175.50", "91.108.56.130", "185.76.151.1", "91.105.192.100"];
const bad = ["1.1.1.1", "8.8.8.8", "149.154.176.1", "149.154.159.255", "localhost", "", "149.154.167.51.evil.com", "999.1.1.1", "::1"];
for (const ip of ok) assert.equal(mod.isTelegramIp(ip), true, ip);
for (const ip of bad) assert.equal(mod.isTelegramIp(ip), false, ip);
console.log(`worker allow-list ok (${ok.length} allowed, ${bad.length} refused)`);
