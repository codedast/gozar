package com.v2ray.ang.util

/**
 * gozar: strips access secrets (subscription/share URLs, UUIDs) from log text
 * before it reaches logcat, the in-app log viewer or exported diagnostics.
 */
object LogRedactor {
    private val URL = Regex("""\b[a-zA-Z][a-zA-Z0-9+.\-]*://[^\s'"<>]+""")
    private val UUID = Regex("""\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b""")

    fun redact(text: String): String =
        UUID.replace(URL.replace(text) { "${it.value.substringBefore("://")}://<redacted>" }, "<uuid>")
}
