package com.mamo.erp

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.viewModels
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.LayoutDirection
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import com.mamo.erp.ui.AndroidScreen
import com.mamo.erp.ui.DashboardScreen
import com.mamo.erp.ui.LoginScreen
import com.mamo.erp.ui.MainViewModel
import com.mamo.erp.ui.PairingScreen
import com.mamo.erp.ui.theme.MamoErpTheme

class MainActivity : ComponentActivity() {
    private val viewModel by viewModels<MainViewModel>()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        setContent {
            MamoErpTheme {
                CompositionLocalProvider(LocalLayoutDirection provides LayoutDirection.Rtl) {
                    val screen by viewModel.currentScreen.collectAsState()
                    val connectionState by viewModel.connectionState.collectAsState()
                    val serverUrl by viewModel.activeServerUrl.collectAsState()
                    val pendingCount by viewModel.pendingOperationsCount.collectAsState()
                    val dashboard by viewModel.dashboard.collectAsState()
                    val statusMessage by viewModel.statusMessage.collectAsState()
                    val isBusy by viewModel.isBusy.collectAsState()

                    val qrLauncher = rememberLauncherForActivityResult(ScanContract()) { result ->
                        if (!result.contents.isNullOrBlank()) {
                            viewModel.pairWithQr(result.contents)
                        }
                    }

                    when (screen) {
                        AndroidScreen.PAIRING -> PairingScreen(
                            serverUrl = serverUrl,
                            statusMessage = statusMessage,
                            isBusy = isBusy,
                            onScanQrClick = {
                                val options = ScanOptions().apply {
                                    setDesiredBarcodeFormats(ScanOptions.QR_CODE)
                                    setPrompt("وجّه الكاميرا نحو رمز QR في شاشة Windows")
                                    setBeepEnabled(true)
                                    setOrientationLocked(false)
                                }
                                qrLauncher.launch(options)
                            },
                            onPairCode = { code -> viewModel.pairWithCode(code) },
                            onDiscoverClick = { viewModel.discoverServerOnly() }
                        )

                        AndroidScreen.LOGIN -> LoginScreen(
                            serverUrl = serverUrl,
                            statusMessage = statusMessage,
                            isBusy = isBusy,
                            onLogin = { user, secret, isPin -> viewModel.login(user, secret, isPin) },
                            onBackToPairing = { viewModel.switchToPairing() }
                        )

                        AndroidScreen.DASHBOARD -> DashboardScreen(
                            userDisplayName = viewModel.userDisplayName,
                            connectionState = connectionState,
                            activeServerUrl = serverUrl,
                            pendingCount = pendingCount,
                            summary = dashboard,
                            statusMessage = statusMessage,
                            onRefresh = { viewModel.refreshDashboard() },
                            onRediscover = { viewModel.discoverServerOnly() },
                            onTestSafeSync = { viewModel.sendSyncHeartbeatOperation() },
                            onLogout = { viewModel.logout() }
                        )
                    }
                }
            }
        }
    }
}
