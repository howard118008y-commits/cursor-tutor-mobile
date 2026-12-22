package tw.heycheng.cursortutor.overlay

import android.animation.ValueAnimator
import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.PointF
import android.graphics.RectF
import android.view.View
import android.view.animation.DecelerateInterpolator
import tw.heycheng.cursortutor.core.Mark
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.sin

/** 畫在整個螢幕上的圈、框、箭頭，和飛過去指的三角形。 */
class MarksView(context: Context) : View(context) {
    private val density = resources.displayMetrics.density
    private val line = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE
        strokeWidth = 4f * density
        strokeCap = Paint.Cap.ROUND
        strokeJoin = Paint.Join.ROUND
        color = MARK_COLOR
        setShadowLayer(4f * density, 0f, 1f * density, Color.argb(150, 0, 0, 0))
    }
    private val labelBackground = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = MARK_COLOR }
    private val labelText = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = Color.BLACK
        textSize = 14f * resources.displayMetrics.scaledDensityCompat()
        isFakeBoldText = true
    }
    private val triangle = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = BRAND_COLOR
        setShadowLayer(8f * density, 0f, 0f, BRAND_COLOR)
    }
    private var marks: List<Mark> = emptyList()
    private var progress = 0f
    private var start = PointF()
    private var animator: ValueAnimator? = null

    /** 從 [from]（平常三角形的位置）飛到第一個圈旁邊。 */
    fun show(newMarks: List<Mark>, from: PointF) {
        marks = newMarks
        start = from
        animator?.cancel()
        animator = ValueAnimator.ofFloat(0f, 1f).apply {
            duration = 550
            interpolator = DecelerateInterpolator()
            addUpdateListener {
                progress = it.animatedValue as Float
                invalidate()
            }
            start()
        }
    }

    fun clear() {
        animator?.cancel()
        marks = emptyList()
        invalidate()
    }

    override fun onDetachedFromWindow() {
        animator?.cancel()
        super.onDetachedFromWindow()
    }

    override fun onDraw(canvas: Canvas) {
        if (marks.isEmpty()) return
        val alpha = (progress * 255).toInt()
        line.alpha = alpha
        labelBackground.alpha = alpha
        labelText.alpha = alpha
        // 先畫線、再畫字，字才不會被別的圈壓住。
        val targets = marks.map { draw(canvas, it) }
        marks.zip(targets).forEach { (mark, target) ->
            // 箭頭的字寫在起點，才不會跟它指的那個圈疊在一起。
            val place = if (mark is Mark.Arrow) RectF(mark.fromX * width, mark.fromY * height, mark.fromX * width, mark.fromY * height) else target
            label(canvas, mark.label, place)
        }

        val tip = targets.first()
        val radius = 13f * density
        val goal = PointF(tip.right + radius * 0.4f, tip.centerY() + radius * 0.5f)
        val lift = sin(progress * Math.PI).toFloat() * 60f * density
        val x = start.x + (goal.x - start.x) * progress
        val y = start.y + (goal.y - start.y) * progress - lift
        canvas.drawPath(TriangleDrawable.path(x.coerceIn(radius, width - radius), y, radius), triangle)
    }

    /** 回傳這個記號要標字的範圍。 */
    private fun draw(canvas: Canvas, mark: Mark): RectF = when (mark) {
        is Mark.Region -> {
            // 稍微畫大一點，不要壓到按鈕上的字。
            val gap = 7f * density
            val area = RectF(mark.left * width, mark.top * height, (mark.left + mark.width) * width, (mark.top + mark.height) * height)
            val inset = line.strokeWidth / 2
            area.inset(-gap, -gap)
            area.set(max(area.left, inset), max(area.top, inset), area.right.coerceAtMost(width - inset), area.bottom.coerceAtMost(height - inset))
            val corner = if (mark.isCircle) minOf(area.width(), area.height()) / 2 else 12f * density
            canvas.drawRoundRect(area, corner, corner, line)
            area
        }
        is Mark.Arrow -> {
            val fromX = mark.fromX * width
            val fromY = mark.fromY * height
            val toX = mark.toX * width
            val toY = mark.toY * height
            canvas.drawLine(fromX, fromY, toX, toY, line)
            val angle = atan2(toY - fromY, toX - fromX)
            val size = minOf(18f * density, hypot(toX - fromX, toY - fromY) / 2)
            for (side in listOf(-0.5f, 0.5f)) {
                canvas.drawLine(toX, toY, toX - size * cos(angle + side), toY - size * sin(angle + side), line)
            }
            RectF(toX - size, toY - size, toX + size, toY + size)
        }
    }

    private fun label(canvas: Canvas, text: String, target: RectF) {
        if (text.isEmpty()) return
        val padding = 8f * density
        val textHeight = labelText.fontMetrics.run { descent - ascent }
        val boxWidth = labelText.measureText(text) + padding * 2
        val boxHeight = textHeight + padding
        val left = (target.centerX() - boxWidth / 2).coerceIn(4f * density, max(4f * density, width - boxWidth - 4f * density))
        val below = target.bottom + 6f * density
        // 下面放不下就放上面。
        val top = if (below + boxHeight < height - 24f * density) below else target.top - boxHeight - 6f * density
        canvas.drawRoundRect(left, top, left + boxWidth, top + boxHeight, boxHeight / 2, boxHeight / 2, labelBackground)
        canvas.drawText(text, left + padding, top + padding / 2 - labelText.fontMetrics.ascent, labelText)
    }

    private fun android.util.DisplayMetrics.scaledDensityCompat() = density * context.resources.configuration.fontScale

    companion object {
        const val MARK_COLOR = 0xFFF5B638.toInt()
        const val BRAND_COLOR = 0xFF3B82F6.toInt()
    }
}
