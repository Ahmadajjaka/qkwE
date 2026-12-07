package com.mamo.erp

import com.mamo.erp.data.model.ConnectionState
import com.mamo.erp.network.UdpDiscoveryClient
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class DiscoveryAndSyncTests {
    @Test
    fun parseAnnouncement_recognizesHotspotAndRouterUrls() {
        val json = """
            {
              "ServiceName": "MAMO_ERP",
              "StoreName": "إدارة أحمد نوار المامو",
              "ServerId": "srv-01",
              "ApiPort": 5050,
              "CandidateBaseUrls": ["http://192.168.1.15:5050", "http://192.168.137.1:5050"],
              "HotspotActive": true
            }
        """.trimIndent()

        val parsed = UdpDiscoveryClient.parseAnnouncement(json)
        assertNotNull(parsed)
        assertEquals("srv-01", parsed!!.serverId)
        assertEquals(5050, parsed.apiPort)
        assertTrue(parsed.hotspotActive)
        assertTrue(parsed.candidateBaseUrls.contains("http://192.168.137.1:5050"))
    }

    @Test
    fun parseAnnouncement_ignoresForeignServices() {
        val json = """{"ServiceName": "OTHER_APP", "ApiPort": 8080}"""
        assertNull(UdpDiscoveryClient.parseAnnouncement(json))
    }

    @Test
    fun connectionState_arabicLabelsMatchRequirements() {
        assertEquals("متصل", ConnectionState.CONNECTED.arabicLabel)
        assertEquals("غير متصل", ConnectionState.DISCONNECTED.arabicLabel)
        assertEquals("يعيد الاتصال", ConnectionState.RECONNECTING.arabicLabel)
    }
}
