package com.mamo.erp.ui

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.mamo.erp.data.model.ConnectionState
import com.mamo.erp.data.model.DashboardSummary
import com.mamo.erp.data.repository.MamoSyncRepository
import com.mamo.erp.network.NetworkConnectivityMonitor
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import org.json.JSONObject

enum class AndroidScreen {
    PAIRING,
    LOGIN,
    DASHBOARD
}

class MainViewModel(application: Application) : AndroidViewModel(application) {
    private val repository = MamoSyncRepository(application)

    private val _currentScreen = MutableStateFlow(
        when {
            !repository.isPaired() -> AndroidScreen.PAIRING
            !repository.hasActiveToken() -> AndroidScreen.LOGIN
            else -> AndroidScreen.DASHBOARD
        }
    )
    val currentScreen: StateFlow<AndroidScreen> = _currentScreen.asStateFlow()

    val connectionState: StateFlow<ConnectionState> = repository.connectionState
    val pendingOperationsCount: StateFlow<Int> = repository.pendingCount
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5000), 0)

    private val _dashboard = MutableStateFlow(DashboardSummary())
    val dashboard: StateFlow<DashboardSummary> = _dashboard.asStateFlow()

    private val _activeServerUrl = MutableStateFlow(repository.currentServerUrl())
    val activeServerUrl: StateFlow<String> = _activeServerUrl.asStateFlow()

    private val _statusMessage = MutableStateFlow<String?>(null)
    val statusMessage: StateFlow<String?> = _statusMessage.asStateFlow()

    private val _isBusy = MutableStateFlow(false)
    val isBusy: StateFlow<Boolean> = _isBusy.asStateFlow()

    val userDisplayName: String
        get() = repository.currentUserDisplayName()

    private val connectivityMonitor = NetworkConnectivityMonitor(application) { hasNetwork ->
        if (hasNetwork) {
            viewModelScope.launch {
                val foundUrl = repository.rediscoverAndSwitchServer()
                if (foundUrl != null) {
                    _activeServerUrl.value = foundUrl
                    _statusMessage.value = "تمت إعادة اكتشاف الخادم المركزي تلقائياً: $foundUrl"
                    refreshDashboard()
                }
            }
        }
    }

    init {
        connectivityMonitor.register()
        viewModelScope.launch {
            repository.signalR.dashboardRefreshEvents.collect {
                refreshDashboard()
            }
        }
        if (_currentScreen.value == AndroidScreen.DASHBOARD) {
            viewModelScope.launch {
                val found = repository.rediscoverAndSwitchServer()
                if (found != null) _activeServerUrl.value = found
                refreshDashboard()
            }
        }
    }

    fun pairWithQr(qrPayload: String) {
        viewModelScope.launch {
            _isBusy.value = true
            _statusMessage.value = null
            val res = repository.pairWithQrJson(qrPayload)
            _isBusy.value = false
            if (res.success) {
                _activeServerUrl.value = repository.currentServerUrl()
                _statusMessage.value = "تم ربط الهاتف بنجاح!"
                _currentScreen.value = AndroidScreen.LOGIN
            } else {
                _statusMessage.value = res.errorMessage ?: "فشل ربط الجهاز."
            }
        }
    }

    fun pairWithCode(tokenCode: String) {
        viewModelScope.launch {
            _isBusy.value = true
            _statusMessage.value = null
            val res = repository.pairWithManualCode(tokenCode)
            _isBusy.value = false
            if (res.success) {
                _activeServerUrl.value = repository.currentServerUrl()
                _statusMessage.value = "تم ربط الهاتف بنجاح!"
                _currentScreen.value = AndroidScreen.LOGIN
            } else {
                _statusMessage.value = res.errorMessage ?: "فشل ربط الجهاز."
            }
        }
    }

    fun discoverServerOnly() {
        viewModelScope.launch {
            _isBusy.value = true
            val found = repository.rediscoverAndSwitchServer()
            _isBusy.value = false
            if (found != null) {
                _activeServerUrl.value = found
                _statusMessage.value = "تم اكتشاف الخادم على: $found"
            } else {
                _statusMessage.value = "لم يتم العثور على الخادم بعد. تأكد من الاتصال بالراوتر أو نقطة اتصال Windows."
            }
        }
    }

    fun login(username: String, secret: String, isPin: Boolean) {
        viewModelScope.launch {
            _isBusy.value = true
            _statusMessage.value = null
            val res = repository.login(username, secret, isPin)
            _isBusy.value = false
            if (res.success) {
                _activeServerUrl.value = repository.currentServerUrl()
                _currentScreen.value = AndroidScreen.DASHBOARD
                refreshDashboard()
            } else {
                _statusMessage.value = res.errorMessage ?: "فشل تسجيل الدخول."
            }
        }
    }

    fun refreshDashboard() {
        viewModelScope.launch {
            val data = repository.fetchDashboard()
            if (data != null) {
                _dashboard.value = data
                _activeServerUrl.value = repository.currentServerUrl()
            }
        }
    }

    fun sendSyncHeartbeatOperation() {
        viewModelScope.launch {
            val payload = JSONObject().apply {
                put("source", "AndroidPhone")
                put("note", "تأكيد مزامنة آمنة من الهاتف")
            }.toString()
            val sentImmediately = repository.enqueueOrSendOperation("MOBILE_SYNC_PING", payload)
            _statusMessage.value = if (sentImmediately) {
                "تمت المزامنة الفورية مع قاعدة البيانات المركزية دون تكرار."
            } else {
                "تم حفظ العملية مؤقتاً في الطابور وستُرسل تلقائياً عند عودة الاتصال."
            }
            refreshDashboard()
        }
    }

    fun logout() {
        repository.logout()
        _currentScreen.value = AndroidScreen.LOGIN
    }

    fun switchToPairing() {
        _currentScreen.value = AndroidScreen.PAIRING
    }

    override fun onCleared() {
        connectivityMonitor.unregister()
        repository.signalR.disconnect()
        super.onCleared()
    }
}
