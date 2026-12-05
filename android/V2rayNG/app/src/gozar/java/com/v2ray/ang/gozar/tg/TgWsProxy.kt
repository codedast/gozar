package com.v2ray.ang.gozar.tg

import okhttp3.Dns
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import okio.ByteString
import okio.ByteString.Companion.toByteString
import java.io.InputStream
import java.io.OutputStream
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.security.MessageDigest
import java.security.SecureRandom
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicInteger
import javax.crypto.Cipher
import javax.crypto.spec.IvParameterSpec
import javax.crypto.spec.SecretKeySpec

/** AES-256-CTR with a 128-bit big-endian counter, as used by MTProto obfuscation. */
class AesCtr(key: ByteArray, iv: ByteArray) {
    private val cipher = Cipher.getInstance("AES/CTR/NoPadding").apply {
        init(Cipher.ENCRYPT_MODE, SecretKeySpec(key, "AES"), IvParameterSpec(iv))
    }

    fun transform(data: ByteArray): ByteArray = cipher.update(data) ?: ByteArray(0)
    fun skip(n: Int) { cipher.update(ByteArray(n)) }
}

/**
 * Telegram-only helper route (owner decision; port of the MIT-licensed Flowseal/tg-ws-proxy,
 * same protocol as the Windows build). A local MTProto proxy on 127.0.0.1 that re-encrypts each
 * Telegram connection and carries it over Telegram's own WebSocket endpoint, then over the owner's
 * own Cloudflare Worker (which only relays to Telegram IPs), then direct TCP. It speaks only
 * Telegram's obfuscated MTProto, so it cannot serve browsers or other apps.
 */
class TgWsProxy(
    private val secret: ByteArray,
    private val port: Int,
    private val workers: List<String> = emptyList(),
) {
    private val pool = Executors.newCachedThreadPool()
    private var server: ServerSocket? = null
    private val active = AtomicInteger()
    @Volatile var lastActivityMs: Long = System.currentTimeMillis(); private set
    val activeConnections: Int get() = active.get()
    @Volatile private var directBlockedUntilMs = 0L
    private val DIRECT_RETRY_AFTER_MS = 10 * 60_000L
    private val DIRECT_OPEN_TIMEOUT_MS = 1_500L

    private val http = OkHttpClient.Builder()
        .connectTimeout(8, TimeUnit.SECONDS)
        .readTimeout(0, TimeUnit.SECONDS)
        .proxy(java.net.Proxy.NO_PROXY)
        .dns(object : Dns {
            // DC2/DC4 WebSocket goes to Telegram's pinned address; other hosts resolve normally.
            override fun lookup(hostname: String): List<InetAddress> =
                PINNED[hostname]?.let { listOf(InetAddress.getByName(it)) } ?: Dns.SYSTEM.lookup(hostname)
        })
        .build()

    fun start() {
        if (server != null) return
        val s = ServerSocket()
        s.bind(InetSocketAddress(InetAddress.getByName("127.0.0.1"), port)) // loopback only
        server = s
        pool.execute {
            while (!s.isClosed) {
                val c = runCatching { s.accept() }.getOrNull() ?: break
                pool.execute { handle(c) }
            }
        }
    }

    fun stop() {
        runCatching { server?.close() }
        server = null
        pool.shutdownNow()
    }

    private fun handle(client: Socket) {
        active.incrementAndGet()
        lastActivityMs = System.currentTimeMillis()
        try {
            client.use { c ->
                c.tcpNoDelay = true
                c.soTimeout = 10_000
                val input = c.getInputStream()
                val out = c.getOutputStream()
                val init = readExactly(input, HANDSHAKE_LEN)
                val hs = tryHandshake(init, secret) ?: return
                c.soTimeout = 0
                val relayInit = generateRelayInit(hs.protoTag, if (hs.isMedia) -hs.dc else hs.dc)
                val crypto = CryptoContext.create(hs.prekeyIv, secret, relayInit)
                val proto = ByteBuffer.wrap(hs.protoTag).order(ByteOrder.LITTLE_ENDIAN).int
                // Telegram's own WebSocket is blocked on many networks (e.g. Iran). After one failure,
                // go straight to the Worker for a while instead of waiting on every connection.
                if (System.currentTimeMillis() >= directBlockedUntilMs) {
                    // Only the first domain, with a short open timeout: where direct works it opens
                    // fast; where it is blocked this costs ~1.5 s once instead of ~20 s.
                    if (bridgeWs(wsDomains(hs.dc, hs.isMedia).take(1).map { "wss://$it/apiws" }, true, input, out, relayInit, crypto, MsgSplitter(relayInit, proto), DIRECT_OPEN_TIMEOUT_MS)) return
                    directBlockedUntilMs = System.currentTimeMillis() + DIRECT_RETRY_AFTER_MS
                }
                val ip = DC_IPS[hs.dc] ?: return
                val workerUrls = workers.map { w -> (if (w.startsWith("ws://")) w else "wss://$w") + "/apiws?dst=$ip&dc=${hs.dc}" }
                if (bridgeWs(workerUrls, false, input, out, relayInit, crypto, null)) return
                bridgeTcp(ip, input, out, relayInit, crypto)
            }
        } catch (_: Exception) {
            // Connection-level failure only affects this Telegram connection.
        } finally {
            active.decrementAndGet()
            lastActivityMs = System.currentTimeMillis()
        }
    }

    /** Opens the first reachable WebSocket and relays until either side closes. */
    private fun bridgeWs(
        urls: List<String>, subprotocol: Boolean, input: InputStream, out: OutputStream,
        relayInit: ByteArray, c: CryptoContext, splitter: MsgSplitter?, openTimeoutMs: Long = 10_000,
    ): Boolean {
        for (url in urls) {
            val opened = CountDownLatch(1)
            val closed = CountDownLatch(1)
            var ok = false
            val req = Request.Builder().url(url).apply { if (subprotocol) header("Sec-WebSocket-Protocol", "binary") }.build()
            val ws = http.newWebSocket(req, object : WebSocketListener() {
                override fun onOpen(webSocket: WebSocket, response: Response) { ok = true; opened.countDown() }
                override fun onMessage(webSocket: WebSocket, bytes: ByteString) {
                    runCatching {
                        synchronized(out) { out.write(c.clientEnc.transform(c.tgDec.transform(bytes.toByteArray()))); out.flush() }
                    }.onFailure { webSocket.cancel() }
                }
                override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) { opened.countDown(); closed.countDown() }
                override fun onClosed(webSocket: WebSocket, code: Int, reason: String) { closed.countDown() }
            })
            if (!opened.await(openTimeoutMs, TimeUnit.MILLISECONDS) || !ok) {
                ws.cancel()
                continue
            }
            ws.send(relayInit.toByteString())
            val buf = ByteArray(65536)
            try {
                while (closed.count > 0) {
                    val n = input.read(buf)
                    if (n <= 0) {
                        splitter?.flush()?.let { ws.send(it.toByteString()) }
                        break
                    }
                    val chunk = c.tgEnc.transform(c.clientDec.transform(buf.copyOf(n)))
                    (splitter?.split(chunk) ?: listOf(chunk)).forEach { ws.send(it.toByteString()) }
                }
            } finally {
                ws.close(1000, null)
            }
            return true
        }
        return false
    }

    private fun bridgeTcp(ip: String, input: InputStream, out: OutputStream, relayInit: ByteArray, c: CryptoContext) {
        Socket().use { remote ->
            remote.connect(InetSocketAddress(ip, 443), 8000)
            val rIn = remote.getInputStream()
            val rOut = remote.getOutputStream()
            rOut.write(relayInit)
            val down = pool.submit {
                val buf = ByteArray(65536)
                runCatching {
                    while (true) {
                        val n = rIn.read(buf); if (n <= 0) break
                        out.write(c.clientEnc.transform(c.tgDec.transform(buf.copyOf(n)))); out.flush()
                    }
                }
            }
            val buf = ByteArray(65536)
            runCatching {
                while (true) {
                    val n = input.read(buf); if (n <= 0) break
                    rOut.write(c.tgEnc.transform(c.clientDec.transform(buf.copyOf(n))))
                }
            }
            down.cancel(true)
        }
    }

    data class Handshake(val dc: Int, val isMedia: Boolean, val protoTag: ByteArray, val prekeyIv: ByteArray)

    class CryptoContext(val clientDec: AesCtr, val clientEnc: AesCtr, val tgEnc: AesCtr, val tgDec: AesCtr) {
        companion object {
            fun create(clientPrekeyIv: ByteArray, secret: ByteArray, relayInit: ByteArray): CryptoContext {
                val cDec = AesCtr(sha256(clientPrekeyIv.copyOfRange(0, 32) + secret), clientPrekeyIv.copyOfRange(32, 48))
                val rev = clientPrekeyIv.reversedArray()
                val cEnc = AesCtr(sha256(rev.copyOfRange(0, 32) + secret), rev.copyOfRange(32, 48))
                cDec.skip(HANDSHAKE_LEN)
                val tEnc = AesCtr(relayInit.copyOfRange(8, 40), relayInit.copyOfRange(40, 56))
                val relayRev = relayInit.copyOfRange(8, 56).reversedArray()
                val tDec = AesCtr(relayRev.copyOfRange(0, 32), relayRev.copyOfRange(32, 48))
                tEnc.skip(HANDSHAKE_LEN)
                return CryptoContext(cDec, cEnc, tEnc, tDec)
            }
        }
    }

    /** Splits the outgoing stream into whole MTProto transport packets, one per WebSocket frame. */
    class MsgSplitter(relayInit: ByteArray, private val proto: Int) {
        private val dec = AesCtr(relayInit.copyOfRange(8, 40), relayInit.copyOfRange(40, 56)).apply { skip(HANDSHAKE_LEN) }
        private var cipher = ByteArray(0)
        private var plain = ByteArray(0)
        private var disabled = false

        fun split(chunk: ByteArray): List<ByteArray> {
            if (disabled) return listOf(chunk)
            cipher += chunk
            plain += dec.transform(chunk)
            val parts = mutableListOf<ByteArray>()
            var off = 0
            while (off < cipher.size) {
                val len = nextLen(off, cipher.size - off) ?: break
                if (len <= 0) {
                    parts += cipher.copyOfRange(off, cipher.size); off = cipher.size; disabled = true; break
                }
                parts += cipher.copyOfRange(off, off + len); off += len
            }
            cipher = cipher.copyOfRange(off, cipher.size)
            plain = plain.copyOfRange(off, plain.size)
            return parts
        }

        fun flush(): ByteArray? = cipher.takeIf { it.isNotEmpty() }?.also { cipher = ByteArray(0); plain = ByteArray(0) }

        private fun u(i: Int) = plain[i].toInt() and 0xff

        private fun nextLen(off: Int, avail: Int): Int? {
            if (proto == ABRIDGED) {
                val first = u(off)
                val (payload, header) = if (first == 0x7f || first == 0xff) {
                    if (avail < 4) return null
                    (u(off + 1) or (u(off + 2) shl 8) or (u(off + 3) shl 16)) * 4 to 4
                } else (first and 0x7f) * 4 to 1
                if (payload <= 0) return 0
                return if (avail < header + payload) null else header + payload
            }
            if (avail < 4) return null
            val len = (u(off) or (u(off + 1) shl 8) or (u(off + 2) shl 16) or (u(off + 3) shl 24)) and 0x7fffffff
            if (len <= 0) return 0
            return if (avail < 4 + len) null else 4 + len
        }
    }

    companion object {
        const val DEFAULT_PORT = 21443
        const val HANDSHAKE_LEN = 64
        private const val ABRIDGED = 0xefefefef.toInt()
        private val TAGS = listOf(0xefefefef.toInt(), 0xeeeeeeee.toInt(), 0xdddddddd.toInt())
        private val random = SecureRandom()

        val DC_IPS = mapOf(
            1 to "149.154.175.50", 2 to "149.154.167.51", 3 to "149.154.175.100",
            4 to "149.154.167.91", 5 to "149.154.171.5", 203 to "91.105.192.100",
        )
        private val PINNED = mapOf(
            "kws2.web.telegram.org" to "149.154.167.220", "kws2-1.web.telegram.org" to "149.154.167.220",
            "kws4.web.telegram.org" to "149.154.167.220", "kws4-1.web.telegram.org" to "149.154.167.220",
        )

        fun telegramLink(port: Int, secret: ByteArray): String =
            "tg://proxy?server=127.0.0.1&port=$port&secret=dd" + secret.joinToString("") { "%02x".format(it) }

        fun newSecret(): ByteArray = ByteArray(16).also { random.nextBytes(it) }

        private fun sha256(b: ByteArray) = MessageDigest.getInstance("SHA-256").digest(b)

        private fun le32(b: ByteArray, off: Int) = ByteBuffer.wrap(b, off, 4).order(ByteOrder.LITTLE_ENDIAN).int

        fun wsDomains(dcIn: Int, media: Boolean): List<String> {
            val dc = if (dcIn == 203) 2 else dcIn
            return if (media) listOf("kws$dc-1.web.telegram.org", "kws$dc.web.telegram.org")
            else listOf("kws$dc.web.telegram.org", "kws$dc-1.web.telegram.org")
        }

        /** Decodes the client's 64-byte obfuscated2 init using the proxy secret. */
        fun tryHandshake(init: ByteArray, secret: ByteArray): Handshake? {
            val prekeyIv = init.copyOfRange(8, 56)
            val plain = AesCtr(sha256(prekeyIv.copyOfRange(0, 32) + secret), prekeyIv.copyOfRange(32, 48)).transform(init)
            val tag = le32(plain, 56)
            if (tag !in TAGS) return null
            val dcIdx = ByteBuffer.wrap(plain, 60, 2).order(ByteOrder.LITTLE_ENDIAN).short.toInt()
            var dc = kotlin.math.abs(dcIdx)
            if (dc >= 10000) dc -= 10000
            return Handshake(dc, dcIdx < 0, plain.copyOfRange(56, 60), prekeyIv)
        }

        /** Standard obfuscated2 init towards Telegram (no secret), carrying proto tag and DC. */
        fun generateRelayInit(protoTag: ByteArray, dcIdx: Int): ByteArray {
            val rnd = ByteArray(HANDSHAKE_LEN)
            while (true) {
                random.nextBytes(rnd)
                if ((rnd[0].toInt() and 0xff) == 0xef) continue
                val first = le32(rnd, 0)
                if (first in listOf(0x44414548, 0x54534f50, 0x20544547, 0xeeeeeeee.toInt(), 0xdddddddd.toInt(), 0x02010316)) continue
                if (le32(rnd, 4) == 0) continue
                break
            }
            val encrypted = AesCtr(rnd.copyOfRange(8, 40), rnd.copyOfRange(40, 56)).transform(rnd)
            val tail = ByteBuffer.allocate(8).order(ByteOrder.LITTLE_ENDIAN).put(protoTag).putShort(dcIdx.toShort())
                .put(ByteArray(2).also { random.nextBytes(it) }).array()
            val result = rnd.copyOf()
            for (i in 0 until 8) result[56 + i] = (tail[i].toInt() xor encrypted[56 + i].toInt() xor rnd[56 + i].toInt()).toByte()
            return result
        }

        private fun readExactly(input: InputStream, n: Int): ByteArray {
            val b = ByteArray(n)
            var off = 0
            while (off < n) {
                val r = input.read(b, off, n - off)
                if (r < 0) throw java.io.EOFException()
                off += r
            }
            return b
        }
    }
}
