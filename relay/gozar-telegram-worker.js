// gozar Telegram relay — Cloudflare Worker for the owner's own (free) Cloudflare account.
//
// Based on the MIT-licensed Flowseal/tg-ws-proxy worker, with one essential change:
// the destination is NOT free. Only Telegram's official IPv4 ranges on port 443 are
// accepted (https://core.telegram.org/resources/cidr.txt, fetched 2026-09-25), so this
// worker cannot be used as a general proxy for browsers or other apps (docs/DECISIONS.md).
//
// The gozar apps connect with:  wss://<worker-domain>/apiws?dst=<telegram DC IPv4>
// and then speak Telegram's obfuscated MTProto; the worker only relays bytes.

import { connect } from "cloudflare:sockets";

const TELEGRAM_V4 = [
  "91.108.56.0/22", "91.108.4.0/22", "91.108.8.0/22", "91.108.16.0/22",
  "91.108.12.0/22", "149.154.160.0/20", "91.105.192.0/23", "91.108.20.0/22",
  "185.76.151.0/24",
];

function ipv4ToInt(ip) {
  const p = ip.split(".");
  if (p.length !== 4) return null;
  let n = 0;
  for (const s of p) {
    if (!/^\d{1,3}$/.test(s)) return null;
    const v = Number(s);
    if (v > 255) return null;
    n = n * 256 + v;
  }
  return n;
}

function isTelegramIp(ip) {
  const n = ipv4ToInt(ip);
  if (n === null) return false;
  return TELEGRAM_V4.some((cidr) => {
    const [base, bits] = cidr.split("/");
    const size = 2 ** (32 - Number(bits));
    const start = ipv4ToInt(base);
    return n >= start && n < start + size;
  });
}

async function toBytes(data) {
  if (data instanceof ArrayBuffer) return new Uint8Array(data);
  if (data && typeof data.arrayBuffer === "function") return new Uint8Array(await data.arrayBuffer());
  return new Uint8Array();
}

export default {
  async fetch(request) {
    if ((request.headers.get("Upgrade") || "").toLowerCase() !== "websocket") {
      return new Response("Not found", { status: 404 });
    }
    const url = new URL(request.url);
    const dst = url.searchParams.get("dst") || "";
    if (url.pathname !== "/apiws" || !isTelegramIp(dst)) {
      // Anything that is not a Telegram DC is refused: no general proxying.
      return new Response("Forbidden", { status: 403 });
    }

    const pair = new WebSocketPair();
    const client = pair[0];
    const server = pair[1];
    server.accept();

    const socket = connect({ hostname: dst, port: 443 });
    const writer = socket.writable.getWriter();
    const reader = socket.readable.getReader();
    const close = () => {
      try { server.close(); } catch (_) {}
      try { socket.close(); } catch (_) {}
    };

    server.addEventListener("message", async (ev) => {
      try { await writer.write(await toBytes(ev.data)); } catch (_) { close(); }
    });
    server.addEventListener("close", close);
    server.addEventListener("error", close);

    (async () => {
      try {
        while (true) {
          const { value, done } = await reader.read();
          if (done) break;
          server.send(value);
        }
      } catch (_) {}
      close();
    })();

    return new Response(null, { status: 101, webSocket: client });
  },
};
