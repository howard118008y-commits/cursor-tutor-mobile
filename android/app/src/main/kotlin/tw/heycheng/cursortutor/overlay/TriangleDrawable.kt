package tw.heycheng.cursortutor.overlay

import android.graphics.Canvas
import android.graphics.ColorFilter
import android.graphics.Paint
import android.graphics.Path
import android.graphics.PixelFormat
import android.graphics.drawable.Drawable

/** 游標助教的藍色三角形。 */
class TriangleDrawable(color: Int) : Drawable() {
    private val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply { this.color = color }

    override fun draw(canvas: Canvas) = canvas.drawPath(path(bounds.exactCenterX(), bounds.exactCenterY(), bounds.width() / 2f), paint)

    override fun setAlpha(alpha: Int) { paint.alpha = alpha }
    override fun setColorFilter(filter: ColorFilter?) { paint.colorFilter = filter }

    @Deprecated("系統要求要有")
    override fun getOpacity() = PixelFormat.TRANSLUCENT

    companion object {
        /** 像滑鼠游標一樣，尖端朝左上。 */
        fun path(x: Float, y: Float, radius: Float) = Path().apply {
            moveTo(x - radius * 0.72f, y - radius * 0.72f)
            lineTo(x + radius * 0.86f, y - radius * 0.06f)
            lineTo(x + radius * 0.08f, y + radius * 0.12f)
            lineTo(x - radius * 0.1f, y + radius * 0.9f)
            close()
        }
    }
}
