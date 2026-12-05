package com.v2ray.ang.gozar.ui

import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Button
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import coil3.compose.AsyncImage
import coil3.request.ImageRequest
import com.v2ray.ang.AppConfig
import com.v2ray.ang.R
import com.v2ray.ang.handler.MmkvManager
import com.v2ray.ang.util.AppIconFetcher
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** An app the user can open from the launcher (what customers recognise, e.g. their bank app). */
data class LaunchableApp(val packageName: String, val label: String)

/**
 * The simple per-app choice: apps ticked here do not go through the VPN (bypass mode). It writes
 * the same upstream settings the technical per-app screen uses, so both stay consistent.
 */
object BypassApps {
    fun selected(): Set<String> =
        if (MmkvManager.decodeSettingsBool(AppConfig.PREF_PER_APP_PROXY, false) &&
            MmkvManager.decodeSettingsBool(AppConfig.PREF_BYPASS_APPS, false)
        ) MmkvManager.decodeSettingsStringSet(AppConfig.PREF_PER_APP_PROXY_SET).orEmpty() else emptySet()

    fun save(packages: Set<String>) {
        MmkvManager.encodeSettings(AppConfig.PREF_PER_APP_PROXY_SET, packages.toMutableSet())
        MmkvManager.encodeSettings(AppConfig.PREF_BYPASS_APPS, true)
        MmkvManager.encodeSettings(AppConfig.PREF_PER_APP_PROXY, packages.isNotEmpty())
    }

    /** Launcher apps only (no background system packages), sorted by name; excludes gozar itself. */
    suspend fun load(context: Context): List<LaunchableApp> = withContext(Dispatchers.IO) {
        val pm = context.packageManager
        val intent = Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER)
        val infos = if (android.os.Build.VERSION.SDK_INT >= 33) {
            pm.queryIntentActivities(intent, PackageManager.ResolveInfoFlags.of(PackageManager.MATCH_ALL.toLong()))
        } else {
            queryLauncherLegacy(pm, intent)
        }
        infos.map { it.activityInfo.packageName to it.loadLabel(pm).toString() }
            .filter { it.first != context.packageName }
            .distinctBy { it.first }
            .map { LaunchableApp(it.first, it.second) }
            .sortedBy { it.label.lowercase() }
    }

    /** API 24–32 fallback: the flags-object overload only exists from API 33. Remove when minSdk >= 33. */
    @Suppress("DEPRECATION")
    private fun queryLauncherLegacy(pm: PackageManager, intent: Intent) = pm.queryIntentActivities(intent, PackageManager.MATCH_ALL)
}

@Composable
fun BypassAppsDialog(onSaved: (Int) -> Unit, onClose: () -> Unit) {
    val context = LocalContext.current
    var apps by remember { mutableStateOf<List<LaunchableApp>?>(null) }
    var chosen by remember { mutableStateOf(BypassApps.selected()) }
    var query by rememberSaveable { mutableStateOf("") }
    LaunchedEffect(Unit) { apps = BypassApps.load(context) }

    Dialog(onDismissRequest = onClose, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        Surface(color = MaterialTheme.colorScheme.background, modifier = Modifier.fillMaxSize()) {
            Column(Modifier.safeDrawingPadding().padding(16.dp)) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    IconBadge(R.drawable.gz_ic_apps, MaterialTheme.colorScheme.primary)
                    Spacer(Modifier.width(12.dp))
                    Text(stringResource(R.string.gz_bypass_title), style = MaterialTheme.typography.titleLarge, modifier = Modifier.weight(1f))
                }
                Spacer(Modifier.height(8.dp))
                Text(stringResource(R.string.gz_bypass_desc), style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                Spacer(Modifier.height(8.dp))
                OutlinedTextField(
                    value = query,
                    onValueChange = { query = it },
                    placeholder = { Text(stringResource(R.string.gz_bypass_search)) },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                val list = apps
                if (list == null) {
                    CircularProgressIndicator(Modifier.padding(32.dp).align(Alignment.CenterHorizontally))
                } else {
                    val shown = remember(list, query, chosen) {
                        // Ticked apps first, so the user sees their choices at a glance.
                        list.filter { query.isBlank() || it.label.contains(query, ignoreCase = true) }
                            .sortedByDescending { it.packageName in chosen }
                    }
                    LazyColumn(Modifier.weight(1f).padding(top = 8.dp)) {
                        items(shown, key = { it.packageName }) { app ->
                            val on = app.packageName in chosen
                            Row(
                                verticalAlignment = Alignment.CenterVertically,
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .clickable(role = Role.Checkbox) {
                                        chosen = if (on) chosen - app.packageName else chosen + app.packageName
                                    }
                                    .padding(vertical = 8.dp),
                            ) {
                                val model = remember(app.packageName) {
                                    ImageRequest.Builder(context).data("appicon:${app.packageName}")
                                        .fetcherFactory(AppIconFetcher.Factory(context)).build()
                                }
                                AsyncImage(model, contentDescription = null, contentScale = ContentScale.Fit, modifier = Modifier.size(36.dp),
                                    error = painterResource(R.drawable.gz_ic_apps), fallback = painterResource(R.drawable.gz_ic_apps))
                                Spacer(Modifier.width(12.dp))
                                Text(app.label, maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.weight(1f))
                                Checkbox(checked = on, onCheckedChange = null)
                            }
                        }
                    }
                }
                Row(verticalAlignment = Alignment.CenterVertically) {
                    TextButton(onClick = onClose) { Text(stringResource(R.string.gz_add_cancel)) }
                    Spacer(Modifier.weight(1f))
                    Button(onClick = { BypassApps.save(chosen); onSaved(chosen.size) }) { Text(stringResource(R.string.gz_bypass_save)) }
                }
            }
        }
    }
}
