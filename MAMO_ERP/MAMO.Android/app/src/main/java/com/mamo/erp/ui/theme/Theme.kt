package com.mamo.erp.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

val NavyPrimary = Color(0xFF0B1426)
val NavySurface = Color(0xFF111E36)
val ChampagneGold = Color(0xFFD4AF37)
val ChampagneSoft = Color(0xFFE8CFA0)
val IvoryCanvas = Color(0xFFFAF8F2)
val CardWhite = Color(0xFFFFFFFF)
val SlateMuted = Color(0xFF64748B)
val EmeraldSuccess = Color(0xFF0F9D58)
val AmberWarning = Color(0xFFD97706)
val CrimsonDanger = Color(0xFFDC2626)

private val MamoColorScheme = lightColorScheme(
    primary = ChampagneGold,
    onPrimary = NavyPrimary,
    secondary = NavySurface,
    onSecondary = IvoryCanvas,
    background = IvoryCanvas,
    onBackground = NavyPrimary,
    surface = CardWhite,
    onSurface = NavyPrimary
)

@Composable
fun MamoErpTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = MamoColorScheme,
        content = content
    )
}
