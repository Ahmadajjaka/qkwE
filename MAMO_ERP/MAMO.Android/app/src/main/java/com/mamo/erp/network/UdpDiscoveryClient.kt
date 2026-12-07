package com.mamo.erp.network

import com.mamo.erp.data.model.ServerDiscoveryResult
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.InetSocketAddress

class UdpDiscoveryClient {
    companion object {
        const val PROBE_PORT = 5052
        const val BROADCAST_LISTEN_PORT = 5051
        const val PROBE_MAGIC = "MAMO_ERP_DISCOVER"
        const val WINDOWS_HOTSPOT_DEFAULT_HOST = "192.168.137.1"

        fun parseAnnouncement(jsonText: String): ServerDiscoveryResult? {
            return try {
                val obj = JSONObject(jsonText)
                if (obj.optString("ServiceName") != "MAMO_ERP") return null
                val urlsArray = obj.optJSONArray("CandidateBaseUrls")
                val urls = mutableListOf<String>()
                if (urlsArray != null) {
                    for (i in 0 until urlsArray.length()) {
                        val u = urlsArray.optString(i)
                        if (u.isNotBlank()) urls.add(u)
                    }
                }
                ServerDiscoveryResult(
                    serverId = obj.optString("ServerId"),
                    storeName = obj.optString("StoreName", "إدارة أحمد نوار المامو"),
                    apiPort = obj.optInt("ApiPort", 5050),
                    candidateBaseUrls = urls,
                    hotspotActive = obj.optBoolean("HotspotActive", false)
                )
            } catch (_: Exception) {
                null
            }
        }
    }

    suspend fun discoverServer(timeoutMs: Int = 2500): ServerDiscoveryResult? = withContext(Dispatchers.IO) {
        // 1. Send direct probe to broadcast AND Windows Mobile Hotspot default gateway (192.168.137.1)
        var socket: DatagramSocket? = null
        try {
            socket = DatagramSocket().apply {
                broadcast = true
                soTimeout = timeoutMs
            }

            val probeBytes = PROBE_MAGIC.toByteArray(Charsets.UTF_8)
            val targets = listOf("255.255.255.255", WINDOWS_HOTSPOT_DEFAULT_HOST)
            for (target in targets) {
                try {
                    val addr = InetAddress.getByName(target)
                    socket.send(DatagramPacket(probeBytes, probeBytes.size, addr, PROBE_PORT))
                } catch (_: Exception) {
                    // Ignore unreachable target on current subnet
                }
            }

            val buffer = ByteArray(4096)
            val responsePacket = DatagramPacket(buffer, buffer.size)
            socket.receive(responsePacket)
            val json = String(responsePacket.data, 0, responsePacket.length, Charsets.UTF_8)
            val parsed = parseAnnouncement(json)
            if (parsed != null) return@withContext parsed
        } catch (_: Exception) {
            // Fall through to passive broadcast listener
        } finally {
            socket?.close()
        }

        // 2. Fallback: listen briefly on passive broadcast port 5051
        var listenSocket: DatagramSocket? = null
        try {
            listenSocket = DatagramSocket(null).apply {
                reuseAddress = true
                bind(InetSocketAddress(BROADCAST_LISTEN_PORT))
                soTimeout = timeoutMs
            }
            val buffer = ByteArray(4096)
            val packet = DatagramPacket(buffer, buffer.size)
            listenSocket.receive(packet)
            val json = String(packet.data, 0, packet.length, Charsets.UTF_8)
            return@withContext parseAnnouncement(json)
        } catch (_: Exception) {
            null
        } finally {
            listenSocket?.close()
        }
    }
}
