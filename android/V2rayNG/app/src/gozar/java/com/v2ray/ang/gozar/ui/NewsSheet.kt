package com.v2ray.ang.gozar.ui

import android.icu.text.DateFormat
import android.icu.util.ULocale
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.core.os.ConfigurationCompat
import com.v2ray.ang.R
import com.v2ray.ang.gozar.news.ChannelPost
import java.util.Date
import java.util.Locale

/** Inbox of the last channel posts (newest first). Post text is untrusted and shown as plain text only. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun NewsSheet(posts: List<ChannelPost>, lastSyncMs: Long, onOpen: (ChannelPost) -> Unit, onDismiss: () -> Unit) {
    val locale = ConfigurationCompat.getLocales(LocalConfiguration.current).get(0) ?: Locale.getDefault()
    val uLocale = if (locale.language == "fa") ULocale("fa_IR@calendar=persian") else ULocale.forLocale(locale)
    val fmt = DateFormat.getDateTimeInstance(DateFormat.MEDIUM, DateFormat.SHORT, uLocale)
    ModalBottomSheet(onDismissRequest = onDismiss, sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true)) {
        Column(Modifier.navigationBarsPadding().padding(horizontal = 16.dp)) {
            Text(stringResource(R.string.gz_news_title), style = MaterialTheme.typography.titleLarge)
            Text(
                if (lastSyncMs > 0) stringResource(R.string.gz_news_synced, fmt.format(Date(lastSyncMs))) else stringResource(R.string.gz_news_hint),
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                modifier = Modifier.padding(bottom = 8.dp),
            )
            if (posts.isEmpty()) {
                Text(stringResource(R.string.gz_news_empty), modifier = Modifier.padding(vertical = 24.dp))
            }
            LazyColumn(Modifier.padding(bottom = 16.dp)) {
                items(posts.sortedByDescending { it.id }, key = { it.id }) { p ->
                    Card(
                        shape = RoundedCornerShape(14.dp),
                        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceContainerLowest),
                        modifier = Modifier.fillMaxWidth().padding(vertical = 5.dp),
                    ) {
                        Column(Modifier.padding(14.dp)) {
                            if (p.epochSec > 0) {
                                Text(fmt.format(Date(p.epochSec * 1000)), style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            if (p.text.isNotBlank()) Text(p.text, style = MaterialTheme.typography.bodyMedium, modifier = Modifier.padding(top = 4.dp))
                            if (p.hasMedia) {
                                Text(stringResource(R.string.gz_news_media_note), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            TextButton(onClick = { onOpen(p) }) { Text(stringResource(R.string.gz_news_open_tg)) }
                        }
                    }
                }
            }
        }
    }
}
