package com.mamo.erp.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.Checkbox
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.mamo.erp.data.model.ConnectionState
import com.mamo.erp.data.model.DashboardSummary
import com.mamo.erp.ui.theme.AmberWarning
import com.mamo.erp.ui.theme.CardWhite
import com.mamo.erp.ui.theme.ChampagneGold
import com.mamo.erp.ui.theme.ChampagneSoft
import com.mamo.erp.ui.theme.CrimsonDanger
import com.mamo.erp.ui.theme.EmeraldSuccess
import com.mamo.erp.ui.theme.IvoryCanvas
import com.mamo.erp.ui.theme.NavyPrimary
import com.mamo.erp.ui.theme.NavySurface
import com.mamo.erp.ui.theme.SlateMuted
import java.util.Locale

@Composable
fun PairingScreen(
    serverUrl: String,
    statusMessage: String?,
    isBusy: Boolean,
    onScanQrClick: () -> Unit,
    onPairCode: (String) -> Unit,
    onDiscoverClick: () -> Unit
) {
    var pairingCode by remember { mutableStateOf("") }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(NavyPrimary)
            .padding(24.dp),
        verticalArrangement = Arrangement.Center,
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        Card(
            colors = CardDefaults.cardColors(containerColor = IvoryCanvas),
            shape = RoundedCornerShape(16.dp),
            modifier = Modifier.fillMaxWidth()
        ) {
            Column(modifier = Modifier.padding(24.dp)) {
                Text("MAMO ERP", color = AmberWarning, fontWeight = FontWeight.Bold, fontSize = 14.sp)
                Text("ربط الهاتف بكمبيوتر Windows المركزي", fontSize = 20.sp, fontWeight = FontWeight.Bold, color = NavyPrimary)
                Spacer(Modifier.height(6.dp))
                Text(
                    "إدارة أحمد نوار المامو — اتصل بشبكة الراوتر أو نقطة الاتصال الاحتياطية Windows Hotspot ثم امسح QR.",
                    fontSize = 13.sp,
                    color = SlateMuted
                )

                Spacer(Modifier.height(16.dp))
                if (serverUrl.isNotBlank()) {
                    Text("الخادم المكتشف: $serverUrl", fontSize = 12.sp, color = EmeraldSuccess, fontWeight = FontWeight.SemiBold)
                    Spacer(Modifier.height(8.dp))
                }

                Button(
                    onClick = onScanQrClick,
                    enabled = !isBusy,
                    colors = ButtonDefaults.buttonColors(containerColor = ChampagneGold, contentColor = NavyPrimary),
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text("مسح رمز QR من شاشة الكمبيوتر", fontWeight = FontWeight.Bold)
                }

                Spacer(Modifier.height(14.dp))
                OutlinedTextField(
                    value = pairingCode,
                    onValueChange = { pairingCode = it },
                    label = { Text("أو أدخل رمز الربط المؤقت (6 أرقام)") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )

                Spacer(Modifier.height(10.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                    Button(
                        onClick = { onPairCode(pairingCode) },
                        enabled = !isBusy && pairingCode.isNotBlank(),
                        colors = ButtonDefaults.buttonColors(containerColor = NavySurface, contentColor = IvoryCanvas),
                        modifier = Modifier.weight(1f)
                    ) {
                        Text("تأكيد الربط")
                    }
                    OutlinedButton(
                        onClick = onDiscoverClick,
                        enabled = !isBusy,
                        modifier = Modifier.weight(1f)
                    ) {
                        Text("اكتشاف الخادم")
                    }
                }

                if (!statusMessage.isNullOrBlank()) {
                    Spacer(Modifier.height(12.dp))
                    Text(statusMessage, fontSize = 13.sp, color = NavyPrimary, fontWeight = FontWeight.Medium)
                }
            }
        }
    }
}

@Composable
fun LoginScreen(
    serverUrl: String,
    statusMessage: String?,
    isBusy: Boolean,
    onLogin: (String, String, Boolean) -> Unit,
    onBackToPairing: () -> Unit
) {
    var username by remember { mutableStateOf("") }
    var secret by remember { mutableStateOf("") }
    var isPin by remember { mutableStateOf(false) }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(NavyPrimary)
            .padding(24.dp),
        verticalArrangement = Arrangement.Center
    ) {
        Card(
            colors = CardDefaults.cardColors(containerColor = IvoryCanvas),
            shape = RoundedCornerShape(16.dp),
            modifier = Modifier.fillMaxWidth()
        ) {
            Column(modifier = Modifier.padding(24.dp)) {
                Text("MAMO ERP", color = AmberWarning, fontWeight = FontWeight.Bold, fontSize = 14.sp)
                Text("تسجيل الدخول", fontSize = 22.sp, fontWeight = FontWeight.Bold, color = NavyPrimary)
                Text("إدارة أحمد نوار المامو", fontSize = 13.sp, color = SlateMuted)
                Spacer(Modifier.height(6.dp))
                Text("الخادم: $serverUrl", fontSize = 11.sp, color = SlateMuted)

                Spacer(Modifier.height(16.dp))
                OutlinedTextField(
                    value = username,
                    onValueChange = { username = it },
                    label = { Text("اسم المستخدم") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )

                Spacer(Modifier.height(12.dp))
                OutlinedTextField(
                    value = secret,
                    onValueChange = { secret = it },
                    label = { Text(if (isPin) "رمز PIN" else "كلمة المرور") },
                    visualTransformation = PasswordVisualTransformation(),
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )

                Row(verticalAlignment = Alignment.CenterVertically) {
                    Checkbox(checked = isPin, onCheckedChange = { isPin = it })
                    Text("الدخول برمز PIN", fontSize = 13.sp)
                }

                if (!statusMessage.isNullOrBlank()) {
                    Text(statusMessage, color = CrimsonDanger, fontSize = 13.sp)
                    Spacer(Modifier.height(8.dp))
                }

                Button(
                    onClick = { onLogin(username, secret, isPin) },
                    enabled = !isBusy,
                    colors = ButtonDefaults.buttonColors(containerColor = ChampagneGold, contentColor = NavyPrimary),
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text("دخول إلى النظام المركزي", fontWeight = FontWeight.Bold)
                }

                Spacer(Modifier.height(8.dp))
                OutlinedButton(onClick = onBackToPairing, modifier = Modifier.fillMaxWidth()) {
                    Text("تغيير الربط أو إعادة المسح")
                }
            }
        }
    }
}

@Composable
fun DashboardScreen(
    userDisplayName: String,
    connectionState: ConnectionState,
    activeServerUrl: String,
    pendingCount: Int,
    summary: DashboardSummary,
    statusMessage: String?,
    onRefresh: () -> Unit,
    onRediscover: () -> Unit,
    onTestSafeSync: () -> Unit,
    onLogout: () -> Unit
) {
    val statusColor = when (connectionState) {
        ConnectionState.CONNECTED -> EmeraldSuccess
        ConnectionState.RECONNECTING -> AmberWarning
        ConnectionState.DISCONNECTED -> CrimsonDanger
    }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(IvoryCanvas)
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        // Header Card
        Card(
            colors = CardDefaults.cardColors(containerColor = NavyPrimary),
            shape = RoundedCornerShape(14.dp),
            modifier = Modifier.fillMaxWidth()
        ) {
            Column(modifier = Modifier.padding(16.dp)) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column {
                        Text("MAMO ERP", color = ChampagneGold, fontWeight = FontWeight.Bold, fontSize = 16.sp)
                        Text("إدارة أحمد نوار المامو", color = ChampagneSoft, fontSize = 12.sp)
                    }
                    Box(
                        modifier = Modifier
                            .background(statusColor, RoundedCornerShape(8.dp))
                            .padding(horizontal = 10.dp, vertical = 5.dp)
                    ) {
                        Text(connectionState.arabicLabel, color = CardWhite, fontSize = 12.sp, fontWeight = FontWeight.Bold)
                    }
                }
                Spacer(Modifier.height(10.dp))
                Text("المستخدم: $userDisplayName", color = IvoryCanvas, fontSize = 13.sp)
                Text("عنوان الخادم الحالي: $activeServerUrl", color = ChampagneSoft, fontSize = 11.sp)
                Text("عمليات قيد الانتظار للمزامنة: $pendingCount", color = IvoryCanvas, fontSize = 12.sp)
            }
        }

        // Action Controls
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
            Button(
                onClick = onRefresh,
                colors = ButtonDefaults.buttonColors(containerColor = ChampagneGold, contentColor = NavyPrimary),
                modifier = Modifier.weight(1f)
            ) {
                Text("تحديث", fontWeight = FontWeight.Bold)
            }
            OutlinedButton(onClick = onRediscover, modifier = Modifier.weight(1f)) {
                Text("إعادة اكتشاف الخادم")
            }
        }

        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
            Button(
                onClick = onTestSafeSync,
                colors = ButtonDefaults.buttonColors(containerColor = NavySurface, contentColor = IvoryCanvas),
                modifier = Modifier.weight(1f)
            ) {
                Text("إرسال نبضة مزامنة آمنة")
            }
            OutlinedButton(onClick = onLogout, modifier = Modifier.weight(0.6f)) {
                Text("خروج")
            }
        }

        if (!statusMessage.isNullOrBlank()) {
            Card(colors = CardDefaults.cardColors(containerColor = CardWhite), modifier = Modifier.fillMaxWidth()) {
                Text(statusMessage, modifier = Modifier.padding(12.dp), fontSize = 13.sp, color = NavyPrimary)
            }
        }

        // KPI Cards (Real central SQLite values)
        KpiPairRow("مبيعات اليوم", summary.todaySalesTotal, "مشتريات اليوم", summary.todayPurchasesTotal)
        KpiPairRow("مجمل الربح", summary.grossProfit, "صافي الربح", summary.netProfit)
        KpiPairRow("رصيد الصندوق", summary.cashboxBalance, "المصروفات", summary.todayExpensesTotal)
        KpiPairRow("ديون العملاء", summary.customerDebtsTotal, "ديون الموردين", summary.supplierDebtsTotal)
        KpiPairRow("قيمة المخزون", summary.inventoryTotalValue, "نواقص المخزون", summary.lowStockProductsCount.toDouble())
    }
}

@Composable
private fun KpiPairRow(title1: String, value1: Double, title2: String, value2: Double) {
    Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
        KpiCard(title1, value1, Modifier.weight(1f))
        KpiCard(title2, value2, Modifier.weight(1f))
    }
}

@Composable
private fun KpiCard(title: String, value: Double, modifier: Modifier = Modifier) {
    Card(
        colors = CardDefaults.cardColors(containerColor = CardWhite),
        shape = RoundedCornerShape(12.dp),
        modifier = modifier
    ) {
        Column(modifier = Modifier.padding(14.dp)) {
            Text(title, fontSize = 12.sp, color = SlateMuted)
            Spacer(Modifier.height(6.dp))
            Text(
                text = String.format(Locale.US, "%,.2f", value),
                fontSize = 18.sp,
                fontWeight = FontWeight.Bold,
                color = NavyPrimary
            )
        }
    }
}
