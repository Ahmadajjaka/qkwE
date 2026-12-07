package com.mamo.erp.network

import com.mamo.erp.data.model.ConnectionState
import com.microsoft.signalr.HubConnection
import com.microsoft.signalr.HubConnectionBuilder
import com.microsoft.signalr.HubConnectionState
import io.reactivex.rxjava3.core.Single
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch

class SignalRManager {
    private val scope = CoroutineScope(Dispatchers.IO + SupervisorJob())
    private var hubConnection: HubConnection? = null
    private var reconnectJob: Job? = null
    private var isManuallyStopped = false

    private var currentBaseUrl: String? = null
    private var currentJwtToken: String? = null
    private var currentDeviceId: String? = null

    private val _connectionState = MutableStateFlow(ConnectionState.DISCONNECTED)
    val connectionState: StateFlow<ConnectionState> = _connectionState.asStateFlow()

    private val _dashboardRefreshEvents = MutableSharedFlow<String>(extraBufferCapacity = 8)
    val dashboardRefreshEvents: SharedFlow<String> = _dashboardRefreshEvents.asSharedFlow()

    fun connect(baseUrl: String, jwtToken: String, deviceIdentifier: String) {
        currentBaseUrl = baseUrl.trimEnd('/')
        currentJwtToken = jwtToken
        currentDeviceId = deviceIdentifier
        isManuallyStopped = false

        restartConnection()
    }

    fun updateServerUrlAndReconnect(newBaseUrl: String) {
        currentBaseUrl = newBaseUrl.trimEnd('/')
        if (!isManuallyStopped && !currentJwtToken.isNullOrBlank() && !currentDeviceId.isNullOrBlank()) {
            restartConnection()
        }
    }

    private fun restartConnection() {
        reconnectJob?.cancel()
        scope.launch {
            try {
                hubConnection?.stop()?.blockingAwait()
            } catch (_: Exception) {
            }

            val base = currentBaseUrl ?: return@launch
            val token = currentJwtToken ?: return@launch
            val deviceId = currentDeviceId ?: return@launch

            _connectionState.value = ConnectionState.RECONNECTING

            val hubUrl = "$base/hubs/erp?deviceId=$deviceId"
            val connection = HubConnectionBuilder.create(hubUrl)
                .withAccessTokenProvider(Single.defer { Single.just(currentJwtToken ?: token) })
                .build()

            connection.on("DashboardRefresh", { reason: String ->
                _dashboardRefreshEvents.tryEmit(reason)
            }, String::class.java)

            connection.on("DevicesUpdated", { _: String ->
                _dashboardRefreshEvents.tryEmit("DEVICES_UPDATED")
            }, String::class.java)

            connection.onClosed {
                if (!isManuallyStopped) {
                    _connectionState.value = ConnectionState.RECONNECTING
                    scheduleReconnectLoop()
                } else {
                    _connectionState.value = ConnectionState.DISCONNECTED
                }
            }

            hubConnection = connection
            scheduleReconnectLoop()
        }
    }

    private fun scheduleReconnectLoop() {
        reconnectJob?.cancel()
        reconnectJob = scope.launch {
            val backoffDelaysMs = longArrayOf(1500L, 3000L, 5000L, 10000L, 15000L)
            var attempt = 0

            while (!isManuallyStopped) {
                val connection = hubConnection ?: break
                try {
                    if (connection.connectionState == HubConnectionState.DISCONNECTED) {
                        _connectionState.value = ConnectionState.RECONNECTING
                        connection.start().blockingAwait()
                        _connectionState.value = ConnectionState.CONNECTED
                        currentDeviceId?.let { connection.send("SendHeartbeat", it) }
                        _dashboardRefreshEvents.tryEmit("SIGNALR_RECONNECTED")
                        break
                    } else if (connection.connectionState == HubConnectionState.CONNECTED) {
                        _connectionState.value = ConnectionState.CONNECTED
                        break
                    }
                } catch (_: Exception) {
                    _connectionState.value = ConnectionState.RECONNECTING
                    val waitMs = backoffDelaysMs[minOf(attempt, backoffDelaysMs.lastIndex)]
                    attempt++
                    delay(waitMs)
                }
            }
        }
    }

    fun disconnect() {
        isManuallyStopped = true
        reconnectJob?.cancel()
        _connectionState.value = ConnectionState.DISCONNECTED
        scope.launch {
            try {
                hubConnection?.stop()?.blockingAwait()
            } catch (_: Exception) {
            }
        }
    }
}
