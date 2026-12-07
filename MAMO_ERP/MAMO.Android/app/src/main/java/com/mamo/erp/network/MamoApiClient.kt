package com.mamo.erp.network

import com.mamo.erp.data.model.DashboardSummary
import com.mamo.erp.data.model.LoginResult
import com.mamo.erp.data.model.PairResult
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import org.json.JSONObject
import java.util.concurrent.TimeUnit

class MamoApiClient {
    private val jsonMedia = "application/json; charset=utf-8".toMediaType()

    private val client = OkHttpClient.Builder()
        .connectTimeout(4, TimeUnit.SECONDS)
        .readTimeout(8, TimeUnit.SECONDS)
        .writeTimeout(8, TimeUnit.SECONDS)
        .build()

    suspend fun checkHealth(baseUrl: String): Boolean = withContext(Dispatchers.IO) {
        try {
            val req = Request.Builder()
                .url("${baseUrl.trimEnd('/')}/api/health")
                .get()
                .build()
            client.newCall(req).execute().use { resp ->
                resp.isSuccessful
            }
        } catch (_: Exception) {
            false
        }
    }

    suspend fun pairDevice(
        baseUrl: String,
        tokenCode: String,
        deviceIdentifier: String,
        deviceName: String
    ): PairResult = withContext(Dispatchers.IO) {
        try {
            val bodyJson = JSONObject().apply {
                put("tokenCode", tokenCode)
                put("deviceIdentifier", deviceIdentifier)
                put("deviceName", deviceName)
                put("platform", "AndroidPhone")
            }

            val req = Request.Builder()
                .url("${baseUrl.trimEnd('/')}/api/devices/pair")
                .post(bodyJson.toString().toRequestBody(jsonMedia))
                .build()

            client.newCall(req).execute().use { resp ->
                val raw = resp.body?.string().orEmpty()
                val obj = JSONObject(raw)
                PairResult(
                    success = obj.optBoolean("success", false),
                    errorMessage = obj.optString("errorMessage").takeIf { it.isNotBlank() && it != "null" },
                    deviceId = obj.optString("deviceId").takeIf { it.isNotBlank() && it != "null" },
                    deviceSecret = obj.optString("deviceSecret").takeIf { it.isNotBlank() && it != "null" },
                    serverUrl = obj.optString("serverUrl").takeIf { it.isNotBlank() && it != "null" } ?: baseUrl
                )
            }
        } catch (ex: Exception) {
            PairResult(success = false, errorMessage = "تعذر الاتصال بالخادم المركزي: ${ex.message}")
        }
    }

    suspend fun login(
        baseUrl: String,
        username: String,
        secret: String,
        isPinLogin: Boolean,
        deviceIdentifier: String,
        deviceName: String,
        deviceSecret: String?
    ): LoginResult = withContext(Dispatchers.IO) {
        try {
            val bodyJson = JSONObject().apply {
                put("username", username)
                put("secret", secret)
                put("isPinLogin", isPinLogin)
                put("deviceIdentifier", deviceIdentifier)
                put("deviceName", deviceName)
            }

            val builder = Request.Builder()
                .url("${baseUrl.trimEnd('/')}/api/auth/login")
                .post(bodyJson.toString().toRequestBody(jsonMedia))

            if (!deviceSecret.isNullOrBlank()) {
                builder.addHeader("X-Device-Secret", deviceSecret)
            }

            client.newCall(builder.build()).execute().use { resp ->
                val raw = resp.body?.string().orEmpty()
                val obj = JSONObject(raw)
                val userObj = obj.optJSONObject("user")
                LoginResult(
                    success = obj.optBoolean("success", false),
                    errorMessage = obj.optString("errorMessage").takeIf { it.isNotBlank() && it != "null" },
                    accessToken = obj.optString("accessToken").takeIf { it.isNotBlank() && it != "null" },
                    displayName = userObj?.optString("displayName"),
                    role = userObj?.optString("role")
                )
            }
        } catch (ex: Exception) {
            LoginResult(success = false, errorMessage = "تعذر تسجيل الدخول: ${ex.message}")
        }
    }

    suspend fun fetchDashboardSummary(baseUrl: String, jwtToken: String): DashboardSummary? = withContext(Dispatchers.IO) {
        try {
            val req = Request.Builder()
                .url("${baseUrl.trimEnd('/')}/api/dashboard/summary")
                .addHeader("Authorization", "Bearer $jwtToken")
                .get()
                .build()

            client.newCall(req).execute().use { resp ->
                if (!resp.isSuccessful) return@withContext null
                val obj = JSONObject(resp.body?.string().orEmpty())
                DashboardSummary(
                    todaySalesTotal = obj.optDouble("todaySalesTotal", 0.0),
                    todayPurchasesTotal = obj.optDouble("todayPurchasesTotal", 0.0),
                    grossProfit = obj.optDouble("grossProfit", 0.0),
                    netProfit = obj.optDouble("netProfit", 0.0),
                    todayExpensesTotal = obj.optDouble("todayExpensesTotal", 0.0),
                    cashboxBalance = obj.optDouble("cashboxBalance", 0.0),
                    customerDebtsTotal = obj.optDouble("customerDebtsTotal", 0.0),
                    supplierDebtsTotal = obj.optDouble("supplierDebtsTotal", 0.0),
                    inventoryTotalValue = obj.optDouble("inventoryTotalValue", 0.0),
                    lowStockProductsCount = obj.optInt("lowStockProductsCount", 0),
                    connectedDevicesCount = obj.optInt("connectedDevicesCount", 0),
                    reconnectingDevicesCount = obj.optInt("reconnectingDevicesCount", 0),
                    serverState = obj.optString("serverState", "يعمل"),
                    activeServerUrl = obj.optString("activeServerUrl", baseUrl)
                )
            }
        } catch (_: Exception) {
            null
        }
    }

    suspend fun sendIdempotentOperation(
        baseUrl: String,
        jwtToken: String,
        operationId: String,
        deviceIdentifier: String,
        operationType: String,
        payloadJson: String
    ): Boolean = withContext(Dispatchers.IO) {
        try {
            val bodyJson = JSONObject().apply {
                put("operationId", operationId)
                put("deviceIdentifier", deviceIdentifier)
                put("operationType", operationType)
                put("createdAtUtc", java.time.Instant.now().toString())
                put("payload", JSONObject(payloadJson))
            }

            val req = Request.Builder()
                .url("${baseUrl.trimEnd('/')}/api/sync/operation")
                .addHeader("Authorization", "Bearer $jwtToken")
                .post(bodyJson.toString().toRequestBody(jsonMedia))
                .build()

            client.newCall(req).execute().use { resp ->
                resp.isSuccessful
            }
        } catch (_: Exception) {
            false
        }
    }
}
