package tw.heycheng.cursortutor.ui

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.media.projection.MediaProjectionConfig
import android.media.projection.MediaProjectionManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings.ACTION_MANAGE_OVERLAY_PERMISSION
import android.provider.Settings.canDrawOverlays
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.content.ContextCompat
import androidx.core.net.toUri
import tw.heycheng.cursortutor.data.Settings
import tw.heycheng.cursortutor.overlay.TutorService

class MainActivity : ComponentActivity() {
    private var permissions by mutableStateOf(Permissions())

    private val askPermission = registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { refreshPermissions() }

    private val askScreen = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { result ->
        val data = result.data
        if (result.resultCode == Activity.RESULT_OK && data != null) {
            TutorService.start(this, result.resultCode, data)
            // 退到背景，讓他馬上在自己的畫面上看到三角形。
            moveTaskToBack(true)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // 畫面是深色的，狀態列的字要用白的才看得到。
        enableEdgeToEdge(SystemBarStyle.dark(Color.TRANSPARENT), SystemBarStyle.dark(Color.TRANSPARENT))
        val settings = Settings.of(this)
        setContent {
            TutorTheme {
                HomeScreen(
                    settings = settings,
                    permissions = permissions,
                    running = TutorService.isRunning,
                    onOverlay = {
                        startActivity(Intent(ACTION_MANAGE_OVERLAY_PERMISSION, "package:$packageName".toUri()))
                    },
                    onMicrophone = {
                        val wanted = buildList {
                            add(Manifest.permission.RECORD_AUDIO)
                            if (Build.VERSION.SDK_INT >= 33) add(Manifest.permission.POST_NOTIFICATIONS)
                        }
                        askPermission.launch(wanted.toTypedArray())
                    },
                    onStart = ::startTutor,
                    onStop = { TutorService.stop(this) },
                    onOpenPage = { startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(it))) },
                )
            }
        }
    }

    override fun onResume() {
        super.onResume()
        refreshPermissions()
    }

    private fun refreshPermissions() {
        permissions = Permissions(
            canDraw = canDrawOverlays(this),
            canHear = ContextCompat.checkSelfPermission(this, Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED,
        )
    }

    private fun startTutor() {
        val manager = getSystemService(MediaProjectionManager::class.java)
        // 直接選「整個螢幕」，不要讓他再挑一次。
        val intent = if (Build.VERSION.SDK_INT >= 34) {
            manager.createScreenCaptureIntent(MediaProjectionConfig.createConfigForDefaultDisplay())
        } else {
            manager.createScreenCaptureIntent()
        }
        askScreen.launch(intent)
    }
}

data class Permissions(val canDraw: Boolean = false, val canHear: Boolean = false)
