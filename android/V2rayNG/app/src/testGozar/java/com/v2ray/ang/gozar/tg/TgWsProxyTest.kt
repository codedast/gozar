package com.v2ray.ang.gozar.tg

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.security.MessageDigest
import java.security.SecureRandom

class TgWsProxyTest {
    private fun sha(b: ByteArray) = MessageDigest.getInstance("SHA-256").digest(b)

    /** Client init as Telegram builds it for a "dd" secret proxy. */
    private fun clientInit(secret: ByteArray, dcIdx: Short): ByteArray {
        val init = ByteArray(64).also { SecureRandom().nextBytes(it) }
        init[0] = 0x11
        for (i in 56..59) init[i] = 0xdd.toByte()
        ByteBuffer.wrap(init, 60, 2).order(ByteOrder.LITTLE_ENDIAN).putShort(dcIdx)
        val enc = AesCtr(sha(init.copyOfRange(8, 40) + secret), init.copyOfRange(40, 56)).transform(init)
        val sent = init.copyOf()
        for (i in 56..63) sent[i] = enc[i]
        return sent
    }

    @Test
    fun handshakeDecodesDcAndMedia_rejectsWrongSecret() {
        val secret = TgWsProxy.newSecret()
        val hs = TgWsProxy.tryHandshake(clientInit(secret, -4), secret)!!
        assertEquals(4, hs.dc)
        assertTrue(hs.isMedia)
        assertNull(TgWsProxy.tryHandshake(clientInit(secret, 2), TgWsProxy.newSecret()))
    }

    @Test
    fun relayInitCarriesTagAndDc() {
        val init = TgWsProxy.generateRelayInit(byteArrayOf(0xef.toByte(), 0xef.toByte(), 0xef.toByte(), 0xef.toByte()), 2)
        val plain = AesCtr(init.copyOfRange(8, 40), init.copyOfRange(40, 56)).transform(init)
        assertArrayEquals(ByteArray(4) { 0xef.toByte() }, plain.copyOfRange(56, 60))
        assertEquals(2, ByteBuffer.wrap(plain, 60, 2).order(ByteOrder.LITTLE_ENDIAN).short.toInt())
    }

    @Test
    fun linkIsLoopbackDdSecret() {
        assertEquals("tg://proxy?server=127.0.0.1&port=21443&secret=dd00000000000000000000000000000000", TgWsProxy.telegramLink(21443, ByteArray(16)))
    }

    @Test
    fun splitterCutsIntermediatePackets() {
        val relay = TgWsProxy.generateRelayInit(ByteArray(4) { 0xee.toByte() }, 2)
        // plaintext: two intermediate packets (len 4 + payload) encrypted with the relay stream after the init
        val enc = AesCtr(relay.copyOfRange(8, 40), relay.copyOfRange(40, 56)).apply { skip(64) }
        val plain = byteArrayOf(8, 0, 0, 0) + ByteArray(8) { 1 } + byteArrayOf(4, 0, 0, 0) + ByteArray(4) { 2 }
        val cipher = enc.transform(plain)
        val s = TgWsProxy.MsgSplitter(relay, 0xeeeeeeee.toInt())
        val parts = s.split(cipher.copyOfRange(0, 5)) + s.split(cipher.copyOfRange(5, cipher.size))
        assertEquals(listOf(12, 8), parts.map { it.size })
    }
}
