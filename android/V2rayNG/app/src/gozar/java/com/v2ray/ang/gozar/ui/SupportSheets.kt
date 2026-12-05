package com.v2ray.ang.gozar.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.Text
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.v2ray.ang.R

/** Round tinted badge behind an icon: the app's "sticker" style for support and status items. */
@Composable
fun IconBadge(icon: Int, tint: Color, size: Dp = 44.dp) {
    Box(
        contentAlignment = Alignment.Center,
        modifier = Modifier
            .size(size)
            .clip(CircleShape)
            .background(tint.copy(alpha = 0.16f)),
    ) {
        Icon(painterResource(icon), contentDescription = null, tint = tint, modifier = Modifier.size(size * 0.55f))
    }
}

/** A tappable row with a badge, a title, an optional subtitle and a trailing LTR detail. */
@Composable
fun BadgeRow(icon: Int, tint: Color, title: String, subtitle: String? = null, detail: String? = null, onClick: () -> Unit) {
    Card(
        onClick = onClick,
        shape = RoundedCornerShape(16.dp),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceContainerLow),
        modifier = Modifier.fillMaxWidth(),
    ) {
        Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.padding(horizontal = 14.dp, vertical = 12.dp)) {
            IconBadge(icon, tint)
            Spacer(Modifier.width(14.dp))
            Column(Modifier.weight(1f)) {
                Text(title, style = MaterialTheme.typography.bodyLarge, fontWeight = FontWeight.Medium)
                if (subtitle != null) {
                    Text(subtitle, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            }
            // Usernames are LTR; keep them isolated inside RTL text.
            if (detail != null) Text("⁦$detail⁩", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
}

/** Telegram's own blue: every support row opens Telegram. */
val TelegramBlue = Color(0xFF229ED9)

/**
 * Owner's order: official channel, then the admin, then the shop/support bot (buying, renewing and
 * bot support are the same Telegram account, so they share one button). The Telegram helper route
 * is not here; it has its own button in the top bar.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SupportSheet(onOpen: (TgLink) -> Unit, onDismiss: () -> Unit) {
    ModalBottomSheet(onDismissRequest = onDismiss, sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true)) {
        Column(
            Modifier.navigationBarsPadding().verticalScroll(rememberScrollState()).padding(start = 20.dp, end = 20.dp, bottom = 48.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp),
        ) {
            Text(stringResource(R.string.gz_support), style = MaterialTheme.typography.titleMedium)
            BadgeRow(R.drawable.gz_ic_telegram, TelegramBlue, stringResource(R.string.gz_support_channel), stringResource(R.string.gz_support_channel_desc), "@${TgLink.CHANNEL.username}") { onOpen(TgLink.CHANNEL) }
            BadgeRow(R.drawable.gz_ic_person, TelegramBlue, stringResource(R.string.gz_support_admin), stringResource(R.string.gz_support_admin_desc), "@${TgLink.ADMIN.username}") { onOpen(TgLink.ADMIN) }
            BadgeRow(R.drawable.gz_ic_cart, TelegramBlue, stringResource(R.string.gz_support_shop), stringResource(R.string.gz_support_shop_desc), "@${TgLink.BOT.username}") { onOpen(TgLink.BOT) }
        }
    }
}

/** The Telegram helper route on its own sheet. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun TelegramHelperSheet(actions: HomeActions, onDismiss: () -> Unit) {
    ModalBottomSheet(onDismissRequest = onDismiss, sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true)) {
        Column(Modifier.navigationBarsPadding().verticalScroll(rememberScrollState()).padding(start = 20.dp, end = 20.dp, bottom = 48.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                IconBadge(R.drawable.gz_ic_shield, MaterialTheme.colorScheme.primary, 52.dp)
                Spacer(Modifier.width(14.dp))
                Text(stringResource(R.string.gz_tg_title), style = MaterialTheme.typography.titleLarge)
            }
            Spacer(Modifier.height(8.dp))
            Text(stringResource(R.string.gz_tg_short), style = MaterialTheme.typography.bodyLarge, fontWeight = FontWeight.Medium)
            Spacer(Modifier.height(6.dp))
            TelegramHelperSection(actions)
        }
    }
}
