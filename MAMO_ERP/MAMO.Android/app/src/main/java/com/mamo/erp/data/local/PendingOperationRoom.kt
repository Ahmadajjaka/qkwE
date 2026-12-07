package com.mamo.erp.data.local

import android.content.Context
import androidx.room.Dao
import androidx.room.Database
import androidx.room.Entity
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.Room
import androidx.room.RoomDatabase
import kotlinx.coroutines.flow.Flow
import java.util.UUID

/**
 * Transient queue ONLY for operations created while Wi-Fi / Router is temporarily unavailable.
 * Never acts as an independent ERP database; Windows SQLite remains the single source of truth.
 */
@Entity(tableName = "pending_operations")
data class PendingOperationEntity(
    @PrimaryKey
    val operationId: String,
    val operationType: String,
    val payloadJson: String,
    val createdAtEpochMs: Long,
    val retryCount: Int = 0
)

@Dao
interface PendingOperationDao {
    @Query("SELECT * FROM pending_operations ORDER BY createdAtEpochMs ASC")
    suspend fun getAllPending(): List<PendingOperationEntity>

    @Query("SELECT COUNT(*) FROM pending_operations")
    fun observePendingCount(): Flow<Int>

    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun enqueue(op: PendingOperationEntity)

    @Query("DELETE FROM pending_operations WHERE operationId = :operationId")
    suspend fun deleteByOperationId(operationId: String)

    @Query("UPDATE pending_operations SET retryCount = retryCount + 1 WHERE operationId = :operationId")
    suspend fun incrementRetry(operationId: String)
}

@Database(entities = [PendingOperationEntity::class], version = 1, exportSchema = false)
abstract class MamoLocalDatabase : RoomDatabase() {
    abstract fun pendingOperationDao(): PendingOperationDao

    companion object {
        @Volatile
        private var INSTANCE: MamoLocalDatabase? = null

        fun getInstance(context: Context): MamoLocalDatabase {
            return INSTANCE ?: synchronized(this) {
                INSTANCE ?: Room.databaseBuilder(
                    context.applicationContext,
                    MamoLocalDatabase::class.java,
                    "mamo_transient_queue.db"
                ).build().also { INSTANCE = it }
            }
        }
    }
}

class SessionPreferences(context: Context) {
    private val prefs = context.getSharedPreferences("mamo_erp_session", Context.MODE_PRIVATE)

    var deviceIdentifier: String
        get() {
            var id = prefs.getString("device_identifier", null)
            if (id.isNullOrBlank()) {
                id = "android-${UUID.randomUUID()}"
                prefs.edit().putString("device_identifier", id).apply()
            }
            return id
        }
        set(value) = prefs.edit().putString("device_identifier", value).apply()

    var deviceSecret: String?
        get() = prefs.getString("device_secret", null)
        set(value) = prefs.edit().putString("device_secret", value).apply()

    var serverUrl: String?
        get() = prefs.getString("server_url", null)
        set(value) = prefs.edit().putString("server_url", value).apply()

    var candidateUrls: List<String>
        get() = prefs.getString("candidate_urls", "")
            ?.split("|")
            ?.filter { it.isNotBlank() }
            ?: emptyList()
        set(value) = prefs.edit().putString("candidate_urls", value.joinToString("|")).apply()

    var jwtToken: String?
        get() = prefs.getString("jwt_token", null)
        set(value) = prefs.edit().putString("jwt_token", value).apply()

    var userDisplayName: String?
        get() = prefs.getString("user_display_name", null)
        set(value) = prefs.edit().putString("user_display_name", value).apply()

    fun isPaired(): Boolean = !deviceSecret.isNullOrBlank() && !serverUrl.isNullOrBlank()

    fun clearSessionToken() {
        jwtToken = null
        userDisplayName = null
    }
}
