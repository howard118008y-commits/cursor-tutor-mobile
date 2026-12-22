package tw.heycheng.cursortutor.capture

import android.content.Context
import android.graphics.Bitmap
import android.graphics.PixelFormat
import android.graphics.Point
import android.hardware.display.DisplayManager
import android.hardware.display.VirtualDisplay
import android.media.Image
import android.media.ImageReader
import android.media.projection.MediaProjection
import android.os.Handler
import android.os.HandlerThread
import android.view.Display
import androidx.core.graphics.createBitmap
import androidx.core.graphics.scale
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import tw.heycheng.cursortutor.core.Shot
import java.io.ByteArrayOutputStream

/** 拍手機螢幕。平常不拍，要問問題時才接上去拍一張，省電也比較不會多拍到東西。 */
class ScreenGrabber(private val context: Context, private val projection: MediaProjection) {
    private val thread = HandlerThread("screen").apply { start() }
    private val handler = Handler(thread.looper)
    private var size = screenSize()
    private var reader = newReader(size)
    private val display: VirtualDisplay = checkNotNull(
        projection.createVirtualDisplay(
            "cursor-tutor", size.x, size.y, context.resources.configuration.densityDpi,
            DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR, null, null, handler,
        ),
    ) { "系統不給看螢幕" }

    /** 整個螢幕的大小，包括上下的系統列。 */
    fun screenSize(): Point {
        val screen = context.getSystemService(DisplayManager::class.java).getDisplay(Display.DEFAULT_DISPLAY)
        @Suppress("DEPRECATION")
        return Point().also(screen::getRealSize)
    }

    private fun newReader(size: Point) = ImageReader.newInstance(size.x, size.y, PixelFormat.RGBA_8888, 2)

    suspend fun grab(): Shot? {
        val now = screenSize()
        if (now != size) {
            // 手機轉過方向了。
            size = now
            reader.close()
            reader = newReader(now)
            display.resize(now.x, now.y, context.resources.configuration.densityDpi)
        }
        val frame = CompletableDeferred<Bitmap>()
        reader.setOnImageAvailableListener({ source ->
            source.acquireLatestImage()?.use { image -> if (!frame.isCompleted) frame.complete(image.toBitmap()) }
        }, handler)
        // 剛收起來的圈和字幕，要等一下才會真的從畫面上消失。
        delay(180)
        display.surface = reader.surface
        val bitmap = withTimeoutOrNull(3_000) { frame.await() }
        display.surface = null
        return bitmap?.let { withContext(Dispatchers.Default) { shrink(it) } }
    }

    private fun shrink(bitmap: Bitmap): Shot {
        val ratio = minOf(1f, LONG_EDGE / maxOf(bitmap.width, bitmap.height).toFloat())
        val small = if (ratio < 1f) bitmap.scale((bitmap.width * ratio).toInt(), (bitmap.height * ratio).toInt()) else bitmap
        val output = ByteArrayOutputStream()
        small.compress(Bitmap.CompressFormat.JPEG, 82, output)
        return Shot(output.toByteArray(), small.width, small.height)
    }

    private fun Image.toBitmap(): Bitmap {
        val plane = planes[0]
        // 每一列後面可能多出一點空白，先一起讀進來再切掉。
        val paddedWidth = plane.rowStride / plane.pixelStride
        val padded = createBitmap(paddedWidth, height)
        padded.copyPixelsFromBuffer(plane.buffer)
        return if (paddedWidth == width) padded else Bitmap.createBitmap(padded, 0, 0, width, height)
    }

    fun close() {
        display.release()
        reader.close()
        projection.stop()
        thread.quitSafely()
    }

    private companion object {
        const val LONG_EDGE = 1568f
    }
}
