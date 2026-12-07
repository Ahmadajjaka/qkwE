package com.mamo.erp.data.repository

import android.content.Context
import android.os.Build
import com.mamo.erp.data.local.MamoLocalDatabase
import com.mamo.erp.data.local.PendingOperationEntity
import com.mamo.erp.data.local.SessionPreferences
import com.mamo.erp.data.model.ConnectionState
import com.mamo.erp.data.model.DashboardSummary
import com.mamo.erp.data.model.LoginResult
import com.mamo.erp.data.model.PairResult
import com.mamo.erp.network.MamoApiClient
import com.mamo.erp.network.SignalRManager
import com.mamo.erp.network.UdpDiscoveryClient
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.StateFlow
import org.json.JSONObject
import java.util.UUID

class MamoSyncRepository(context: Context) {
    private val prefs = SessionPreferences(context)
    private val dao = MamoLocalDatabase.getInstance(context).pendingOperationDao()
    private val api = MamoApiClient()
    private val discovery = UdpDiscoveryClient()
    val signalR = SignalRManager()

    val connectionState: StateFlow<ConnectionState> = signalR.connectionState
    val pendingCount: Flow<Int> = dao.observePendingCount()

    fun isPaired(): Boolean = prefs.isPaired()
    fun hasActiveToken(): Boolean = !prefs.jwtToken.isNullOrBlank()
    fun currentServerUrl(): String = prefs.serverUrl.orEmpty()
    fun currentUserDisplayName(): String = prefs.userDisplayName.orEmpty()

    suspend fun rediscoverAndSwitchServer(): String? {
        // 1. Try UDP Discovery (catches both Router IP and Windows Hotspot IP 192.168.137.1)
        val discovered = discovery.discoverServer()
        val candidates = linkedSetOf<String>()
        if (discovered != null) {
            candidates.addAll(discovered.candidateBaseUrls)
        }
        prefs.serverUrl?.let { candidates.add(it) }
        candidates.addAll(prefs.candidateUrls)
        candidates.add("http://${UdpDiscoveryClient.WINDOWS_HOTSPOT_DEFAULT_HOST}:5050")

        for (url in candidates) {
            if (api.checkHealth(url)) {
                prefs.serverUrl = url
                if (discovered != null && discovered.candidateBaseUrls.isNotEmpty()) {
                    prefs.candidateUrls = discovered.candidateBaseUrls
                }
                signalR.updateServerUrlAndReconnect(url)
                flushPendingOperations()
                return url
            }
        }
        return null
    }

    suspend fun pairWithQrJson(qrJson: String): PairResult {
        return try {
            val obj = JSONObject(qrJson)
            val token = obj.getString("token")
            val primaryUrl = obj.getString("primaryUrl")
            val arr = obj.optJSONArray("candidateUrls")
            val candidates = mutableListOf(primaryUrl)
            if (arr != null) {
                for (i in 0 until arr.length()) {
                    val u = arr.optString(i)
                    if (u.isNotBlank() && !candidates.contains(u)) candidates.add(u)
                }
            }
            pairWithManualCode(token, candidates)
        } catch (ex: Exception) {
            PairResult(false, "صيغة رمز QR غير صالحة: ${ex.message}")
        }
    }

    suspend fun pairWithManualCode(tokenCode: String, explicitUrls: List<String> = emptyList()): PairResult {
        val candidates = linkedSetOf<String>()
        candidates.addAll(explicitUrls)
        val discovered = discovery.discoverServer()
        if (discovered != null) {
            candidates.addAll(discovered.candidateBaseUrls)
        }
        prefs.serverUrl?.let { if (it.isNotBlank()) candidates.add(it) }
        candidates.add("http://${UdpDiscoveryClient.WINDOWS_HOTSPOT_DEFAULT_HOST}:5050")

        var reachableUrl: String? = null
        for (url in candidates) {
            if (api.checkHealth(url)) {
                reachableUrl = url
                break
            }
        }

        if (reachableUrl == null) {
            return PairResult(false, "لم يتم العثور على خادم MAMO ERP على الشبكة الحالية أو Hotspot.")
        }

        val deviceName = "${Build.MANUFACTURER} ${Build.MODEL}"
        val result = api.pairDevice(reachableUrl, tokenCode.trim(), prefs.deviceIdentifier, deviceName)
        if (result.success && !result.deviceSecret.isNullOrBlank()) {
            prefs.deviceSecret = result.deviceSecret
            prefs.serverUrl = result.serverUrl ?: reachableUrl
            prefs.candidateUrls = candidates.toList()
        }
        return result
    }

    suspend fun login(username: String, secret: String, isPin: Boolean): LoginResult {
        val activeUrl = rediscoverAndSwitchServer() ?: prefs.serverUrl
            ?: return LoginResult(false, "لم يتم ربط الجهاز بالخادم المركزي بعد.")

        val deviceName = "${Build.MANUFACTURER} ${Build.MODEL}"
        val res = api.login(
            baseUrl = activeUrl,
            username = username,
            secret = secret,
            isPinLogin = isPin,
            deviceIdentifier = prefs.deviceIdentifier,
            deviceName = deviceName,
            deviceSecret = prefs.deviceSecret
        )

        if (res.success && !res.accessToken.isNullOrBlank()) {
            prefs.jwtToken = res.accessToken
            prefs.userDisplayName = res.displayName
            signalR.connect(activeUrl, res.accessToken, prefs.deviceIdentifier)
            flushPendingOperations()
        }

        return res
    }

    suspend fun fetchDashboard(): DashboardSummary? {
        val token = prefs.jwtToken ?: return null
        val url = prefs.serverUrl ?: rediscoverAndSwitchServer() ?: return null
        val direct = api.fetchDashboardSummary(url, token)
        if (direct != null) return direct

        // Attempt automatic server IP rediscovery if primary URL became unreachable (e.g., Router -> Hotspot switch)
        val newUrl = rediscoverAndSwitchServer() ?: return null
        return api.fetchDashboardSummary(newUrl, token)
    }

    suspend fun enqueueOrSendOperation(operationType: String, payloadJson: String): Boolean {
        val op = PendingOperationEntity(
            operationId = UUID.randomUUID().toString(),
            operationType = operationType,
            payloadJson = payloadJson,
            createdAtEpochMs = System.currentTimeMillis()
        )
        dao.enqueue(op)
        flushPendingOperations()
        return dao.getAllPending().none { it.operationId == op.operationId }
    }

    suspend fun flushPendingOperations() {
        val token = prefs.jwtToken ?: return
        val url = prefs.serverUrl ?: return
        val pending = dao.getAllPending()
        for (item in pending) {
            val ok = api.sendIdempotentOperation(
                baseUrl = url,
                jwtToken = token,
                operationId = item.operationId,
                deviceIdentifier = prefs.deviceIdentifier,
                operationType = item.operationType,
                payloadJson = item.payloadJson
            )
            if (ok) {
                dao.deleteByOperationId(item.operationId)
            } else {
                dao.incrementRetry(item.operationId)
                break
            }
        }
    }

    fun logout() {
        signalR.disconnect()
        prefs.clearSessionToken()
    }
}
