package com.v2ray.ang.gozar.ui

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import com.v2ray.ang.R

object GozarColors {
    val Brand = Color(0xFF00634B)
    val Bone = Color(0xFFFAF8F0)
}

// Proposed theme, pending owner approval: emerald + bone (light), deep forest (dark).
private val Light = lightColorScheme(
    primary = GozarColors.Brand,
    onPrimary = Color.White,
    primaryContainer = Color(0xFFCDEBDF),
    onPrimaryContainer = Color(0xFF00201A),
    secondary = Color(0xFF4A6359),
    onSecondary = Color.White,
    secondaryContainer = Color(0xFFE3EDE7),
    onSecondaryContainer = Color(0xFF0B1F18),
    tertiary = Color(0xFF8A5A00),
    onTertiary = Color.White,
    error = Color(0xFFB3261E),
    onError = Color.White,
    errorContainer = Color(0xFFF9DEDC),
    onErrorContainer = Color(0xFF410E0B),
    background = GozarColors.Bone,
    onBackground = Color(0xFF0E2A22),
    surface = GozarColors.Bone,
    onSurface = Color(0xFF0E2A22),
    surfaceVariant = Color(0xFFE6E9E2),
    onSurfaceVariant = Color(0xFF45524C),
    surfaceContainerLowest = Color.White,
    surfaceContainerLow = Color.White,
    surfaceContainer = Color(0xFFF3F1E8),
    surfaceContainerHigh = Color(0xFFEDEBE2),
    surfaceContainerHighest = Color(0xFFE7E5DC),
    outline = Color(0xFF75807A),
    outlineVariant = Color(0xFFC9CFC8),
)

private val Dark = darkColorScheme(
    primary = Color(0xFF6FD8B0),
    onPrimary = Color(0xFF00382A),
    primaryContainer = Color(0xFF00513D),
    onPrimaryContainer = Color(0xFFB4F2D8),
    secondary = Color(0xFFB2CCC1),
    onSecondary = Color(0xFF1D352C),
    secondaryContainer = Color(0xFF223B32),
    onSecondaryContainer = Color(0xFFCEE9DD),
    tertiary = Color(0xFFF1BF6A),
    onTertiary = Color(0xFF442B00),
    error = Color(0xFFF2B8B5),
    onError = Color(0xFF601410),
    errorContainer = Color(0xFF8C1D18),
    onErrorContainer = Color(0xFFF9DEDC),
    background = Color(0xFF0B1A15),
    onBackground = Color(0xFFDDE8E2),
    surface = Color(0xFF0B1A15),
    onSurface = Color(0xFFDDE8E2),
    surfaceVariant = Color(0xFF1C2E27),
    onSurfaceVariant = Color(0xFFB7C6BE),
    surfaceContainerLowest = Color(0xFF07130F),
    surfaceContainerLow = Color(0xFF12241D),
    surfaceContainer = Color(0xFF152A22),
    surfaceContainerHigh = Color(0xFF1B3129),
    surfaceContainerHighest = Color(0xFF213830),
    outline = Color(0xFF81918A),
    outlineVariant = Color(0xFF34453E),
)

private val Vazirmatn = FontFamily(
    Font(R.font.vazirmatn_regular, FontWeight.Normal),
    Font(R.font.vazirmatn_medium, FontWeight.Medium),
    Font(R.font.vazirmatn_bold, FontWeight.Bold),
)

private fun Typography.withFont(f: FontFamily): Typography {
    fun TextStyle.f() = copy(fontFamily = f)
    return copy(
        displayLarge = displayLarge.f(), displayMedium = displayMedium.f(), displaySmall = displaySmall.f(),
        headlineLarge = headlineLarge.f(), headlineMedium = headlineMedium.f(), headlineSmall = headlineSmall.f(),
        titleLarge = titleLarge.f(), titleMedium = titleMedium.f(), titleSmall = titleSmall.f(),
        bodyLarge = bodyLarge.f(), bodyMedium = bodyMedium.f(), bodySmall = bodySmall.f(),
        labelLarge = labelLarge.f(), labelMedium = labelMedium.f(), labelSmall = labelSmall.f(),
    )
}

private val GozarTypography = Typography().withFont(Vazirmatn)

@Composable
fun GozarTheme(dark: Boolean = isSystemInDarkTheme(), content: @Composable () -> Unit) {
    MaterialTheme(colorScheme = if (dark) Dark else Light, typography = GozarTypography, content = content)
}
