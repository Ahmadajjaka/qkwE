package com.mamo.erp.data.model

enum class ConnectionState(val arabicLabel: String) {
    CONNECTED("متصل"),
    RECONNECTING("يعيد الاتصال"),
    DISCONNECTED("غير متصل")
}

data class QrPairingPayload(
    val system: String,
    val store: String,
    val token: String,
    val primaryUrl: String,
    val candidateUrls: List<String>,
    val expiresAtUtc: String
)

data class PairResult(
    val success: Boolean,
    val errorMessage: String? = null,
    val deviceId: String? = null,
    val deviceSecret: String? = null,
    val serverUrl: String? = null
)

data class LoginResult(
    val success: Boolean,
    val errorMessage: String? = null,
    val accessToken: String? = null,
    val displayName: String? = null,
    val role: String? = null
)

data class DashboardSummary(
    val todaySalesTotal: Double = 0.0,
    val todayPurchasesTotal: Double = 0.0,
    val grossProfit: Double = 0.0,
    val netProfit: Double = 0.0,
    val todayExpensesTotal: Double = 0.0,
    val cashboxBalance: Double = 0.0,
    val customerDebtsTotal: Double = 0.0,
    val supplierDebtsTotal: Double = 0.0,
    val inventoryTotalValue: Double = 0.0,
    val lowStockProductsCount: Int = 0,
    val connectedDevicesCount: Int = 0,
    val reconnectingDevicesCount: Int = 0,
    val serverState: String = "غير معروف",
    val activeServerUrl: String = ""
)

data class ServerDiscoveryResult(
    val serverId: String,
    val storeName: String,
    val apiPort: Int,
    val candidateBaseUrls: List<String>,
    val hotspotActive: Boolean
)
