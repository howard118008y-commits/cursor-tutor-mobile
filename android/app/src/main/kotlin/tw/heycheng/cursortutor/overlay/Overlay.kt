package tw.heycheng.cursortutor.overlay

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Color
import android.graphics.PixelFormat
import android.graphics.PointF
import android.graphics.drawable.GradientDrawable
import android.hardware.input.InputManager
import android.os.Build
import android.text.InputType
import android.util.TypedValue
import android.view.Gravity
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.ViewConfiguration
import android.view.ViewGroup
import android.view.WindowManager
import android.view.WindowManager.LayoutParams
import android.view.inputmethod.EditorInfo
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import tw.heycheng.cursortutor.core.Mark
import kotlin.math.abs
import kotlin.math.hypot

/**
 * 浮在其他程式上面的東西：三角形按鈕、字幕、圈、打字框。
 * 字幕和圈放在同一層，而且碰不到，使用者照樣可以操作下面的程式。
 */
class Overlay(private val context: Context, private val actions: Actions) {
    interface Actions {
        fun onTap()
        fun onMenu()
        fun onType(question: String)
        fun onClear()
        fun onQuit()
    }

    private val windows = context.getSystemService(WindowManager::class.java)
    private val density = context.resources.displayMetrics.density
    private val canvasLayer = FrameLayout(context)
    private val marksView = MarksView(context)
    private val caption = TextView(context)
    private val bubble = ImageView(context)
    private val bubbleParams = params(dp(BUBBLE), dp(BUBBLE), LayoutParams.FLAG_NOT_FOCUSABLE)
    private var popup: View? = null
    private var isCanvasShown = false

    init {
        caption.apply {
            setTextColor(Color.WHITE)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 18f)
            gravity = Gravity.CENTER
            background = rounded(Color.argb(235, 15, 17, 21), 18)
            setPadding(dp(18), dp(12), dp(18), dp(12))
            visibility = View.GONE
            accessibilityLiveRegion = View.ACCESSIBILITY_LIVE_REGION_POLITE
        }
        canvasLayer.addView(marksView, FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT))
        canvasLayer.addView(caption)
        placeCaption(isAtTop = true)
        setUpBubble()
        windows.addView(bubble, bubbleParams)
    }

    // region 字幕和圈

    fun setCaption(text: String?) {
        caption.text = text.orEmpty()
        caption.visibility = if (text.isNullOrBlank()) View.GONE else View.VISIBLE
        refreshCanvas()
    }

    /** 平常在最上面；要圈的東西也在上面時，字幕讓到下面去。 */
    private fun placeCaption(isAtTop: Boolean) {
        val side = if (isAtTop) Gravity.TOP else Gravity.BOTTOM
        caption.layoutParams = FrameLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT, side or Gravity.CENTER_HORIZONTAL).apply {
            setMargins(dp(16), dp(52), dp(16), dp(96))
        }
    }

    private fun Mark.isNearTop(): Boolean = when (this) {
        is Mark.Region -> top < CAPTION_AREA
        is Mark.Arrow -> toY < CAPTION_AREA
    }

    fun setMarks(marks: List<Mark>) {
        placeCaption(isAtTop = marks.none { it.isNearTop() })
        if (marks.isEmpty()) marksView.clear() else marksView.show(marks, bubbleCenter())
        marksView.visibility = if (marks.isEmpty()) View.GONE else View.VISIBLE
        refreshCanvas()
    }

    /** 沒東西要顯示時整層拿掉，不要擋在別人的程式上面。 */
    private fun refreshCanvas() {
        val shouldShow = caption.visibility == View.VISIBLE || marksView.visibility == View.VISIBLE
        if (shouldShow == isCanvasShown) return
        isCanvasShown = shouldShow
        if (!shouldShow) return windows.removeView(canvasLayer)
        val params = params(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT, LayoutParams.FLAG_NOT_FOCUSABLE or LayoutParams.FLAG_NOT_TOUCHABLE)
        // 系統規定太不透明的圖層會擋住點擊，要剛好在上限以下，下面的程式才按得到。
        params.alpha = if (Build.VERSION.SDK_INT >= 31) context.getSystemService(InputManager::class.java).maximumObscuringOpacityForTouch else 0.95f
        windows.addView(canvasLayer, params)
    }

    // endregion

    /** 拍螢幕前先把自己藏起來。 */
    fun setHidden(isHidden: Boolean) {
        val visibility = if (isHidden) View.INVISIBLE else View.VISIBLE
        bubble.visibility = visibility
        canvasLayer.visibility = visibility
        if (isHidden) closePopup()
    }

    fun setState(state: State) {
        val color = when (state) {
            State.IDLE -> MarksView.BRAND_COLOR
            State.LISTENING -> 0xFFEF4444.toInt()
            State.THINKING -> 0xFF8B5CF6.toInt()
            State.SPEAKING -> 0xFF10B981.toInt()
        }
        bubble.background = rounded(color, BUBBLE / 2)
        bubble.contentDescription = when (state) {
            State.IDLE -> "游標助教，點一下說話，長按有更多"
            State.LISTENING -> "正在聽，點一下就送出"
            State.THINKING -> "正在想，點一下停止"
            State.SPEAKING -> "正在說，點一下停止"
        }
        bubble.animate().cancel()
        bubble.alpha = 1f
    }

    enum class State { IDLE, LISTENING, THINKING, SPEAKING }

    // region 三角形按鈕

    private fun bubbleCenter() = PointF(bubbleParams.x + dp(BUBBLE) / 2f, bubbleParams.y + dp(BUBBLE) / 2f)

    @SuppressLint("ClickableViewAccessibility")
    private fun setUpBubble() {
        bubble.setImageDrawable(TriangleDrawable(Color.WHITE))
        bubble.setPadding(dp(15), dp(15), dp(15), dp(15))
        bubble.elevation = 6 * density
        bubble.isClickable = true
        bubble.setOnClickListener { actions.onTap() }
        bubble.setOnLongClickListener { actions.onMenu(); showMenu(); true }
        val screen = context.resources.displayMetrics
        bubbleParams.x = screen.widthPixels - dp(BUBBLE + 12)
        bubbleParams.y = (screen.heightPixels * 0.62f).toInt()
        setState(State.IDLE)

        val slop = ViewConfiguration.get(context).scaledTouchSlop
        var downX = 0f
        var downY = 0f
        var startX = 0
        var startY = 0
        var isDragging = false
        bubble.setOnTouchListener { view, event ->
            when (event.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    downX = event.rawX
                    downY = event.rawY
                    startX = bubbleParams.x
                    startY = bubbleParams.y
                    isDragging = false
                }
                MotionEvent.ACTION_MOVE -> {
                    val moveX = event.rawX - downX
                    val moveY = event.rawY - downY
                    if (!isDragging && hypot(moveX, moveY) > slop) {
                        isDragging = true
                        view.cancelLongPress()
                        view.isPressed = false
                    }
                    if (isDragging) moveBubble(startX + moveX.toInt(), startY + moveY.toInt())
                }
                MotionEvent.ACTION_UP -> if (isDragging) snapToEdge()
            }
            isDragging
        }
    }

    private fun moveBubble(x: Int, y: Int) {
        val metrics = context.resources.displayMetrics
        bubbleParams.x = x.coerceIn(0, metrics.widthPixels - dp(BUBBLE))
        bubbleParams.y = y.coerceIn(dp(30), metrics.heightPixels - dp(BUBBLE))
        windows.updateViewLayout(bubble, bubbleParams)
    }

    /** 放開後靠到比較近的那一邊，不要停在中間擋住內容。 */
    private fun snapToEdge() {
        val width = context.resources.displayMetrics.widthPixels
        val isLeft = abs(bubbleParams.x) < width - bubbleParams.x - dp(BUBBLE)
        moveBubble(if (isLeft) dp(12) else width - dp(BUBBLE + 12), bubbleParams.y)
    }

    /** 手機轉方向後，三角形可能跑到螢幕外面。 */
    fun onScreenChanged() = snapToEdge()

    // endregion

    // region 長按選單、打字框、選項

    private fun showMenu() = showPopup { column ->
        column.addView(button("打字問") { closePopup(); showAskBox() })
        column.addView(button("清掉畫面上的圈") { closePopup(); actions.onClear() })
        column.addView(button("結束游標助教") { closePopup(); actions.onQuit() })
    }

    /** 接下來可以問的問題，點了就問。 */
    fun showChoices(choices: List<String>) {
        if (choices.isEmpty()) return
        showPopup { column ->
            for (choice in choices) column.addView(button(choice) { closePopup(); actions.onType(choice) })
        }
    }

    fun showAskBox() = showPopup(isTyping = true) { column ->
        val field = EditText(context).apply {
            hint = "想問什麼？"
            setTextColor(Color.WHITE)
            setHintTextColor(Color.argb(150, 255, 255, 255))
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 18f)
            inputType = InputType.TYPE_CLASS_TEXT
            imeOptions = EditorInfo.IME_ACTION_SEND
            background = null
            setPadding(dp(14), dp(12), dp(14), dp(12))
            contentDescription = "輸入問題"
        }
        fun send() {
            val question = field.text.toString().trim()
            if (question.isEmpty()) return
            closePopup()
            actions.onType(question)
        }
        // 螢幕鍵盤的送出鍵，和外接鍵盤的 Enter。
        field.setOnEditorActionListener { _, action, event ->
            val isEnterKey = event?.keyCode == KeyEvent.KEYCODE_ENTER || event?.keyCode == KeyEvent.KEYCODE_NUMPAD_ENTER
            if (action == EditorInfo.IME_ACTION_SEND || isEnterKey && event?.action == KeyEvent.ACTION_DOWN) send()
            action == EditorInfo.IME_ACTION_SEND || isEnterKey
        }
        column.addView(field, LinearLayout.LayoutParams(dp(300), ViewGroup.LayoutParams.WRAP_CONTENT))
        column.addView(button("送出", ::send))
        field.requestFocus()
    }

    private fun showPopup(isTyping: Boolean = false, fill: (LinearLayout) -> Unit) {
        closePopup()
        val column = LinearLayout(context).apply {
            orientation = LinearLayout.VERTICAL
            background = rounded(Color.argb(245, 22, 25, 31), 18)
            setPadding(dp(6), dp(6), dp(6), dp(6))
            elevation = 8 * density
        }
        fill(column)
        // 點到外面就收起來。
        column.setOnTouchListener { view, event ->
            if (event.actionMasked == MotionEvent.ACTION_OUTSIDE) closePopup() else if (event.actionMasked == MotionEvent.ACTION_UP) view.performClick()
            false
        }
        val focus = if (isTyping) 0 else LayoutParams.FLAG_NOT_FOCUSABLE
        val params = params(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT, focus or LayoutParams.FLAG_NOT_TOUCH_MODAL or LayoutParams.FLAG_WATCH_OUTSIDE_TOUCH)
        if (isTyping) {
            params.gravity = Gravity.TOP or Gravity.CENTER_HORIZONTAL
            params.y = dp(120)
            params.softInputMode = LayoutParams.SOFT_INPUT_STATE_ALWAYS_VISIBLE
        } else {
            column.measure(View.MeasureSpec.UNSPECIFIED, View.MeasureSpec.UNSPECIFIED)
            val screen = context.resources.displayMetrics
            val isOnLeft = bubbleCenter().x < screen.widthPixels / 2
            params.x = if (isOnLeft) bubbleParams.x + dp(BUBBLE + 8) else (bubbleParams.x - column.measuredWidth - dp(8)).coerceAtLeast(dp(8))
            params.y = (bubbleCenter().y - column.measuredHeight / 2f).toInt().coerceIn(dp(40), maxOf(dp(40), screen.heightPixels - column.measuredHeight - dp(40)))
        }
        windows.addView(column, params)
        popup = column
    }

    fun closePopup() {
        popup?.let(windows::removeView)
        popup = null
    }

    private fun button(text: String, onClick: () -> Unit) = TextView(context).apply {
        this.text = text
        setTextColor(Color.WHITE)
        setTextSize(TypedValue.COMPLEX_UNIT_SP, 16f)
        minHeight = dp(48)
        gravity = Gravity.CENTER_VERTICAL
        setPadding(dp(16), 0, dp(16), 0)
        isClickable = true
        isFocusable = true
        setOnClickListener { onClick() }
        val ripple = TypedValue()
        context.theme.resolveAttribute(android.R.attr.selectableItemBackground, ripple, true)
        setBackgroundResource(ripple.resourceId)
    }

    // endregion

    fun close() {
        closePopup()
        if (isCanvasShown) windows.removeView(canvasLayer)
        isCanvasShown = false
        windows.removeView(bubble)
    }

    private fun params(width: Int, height: Int, flags: Int) = LayoutParams(
        width, height, LayoutParams.TYPE_APPLICATION_OVERLAY,
        flags or LayoutParams.FLAG_LAYOUT_IN_SCREEN or LayoutParams.FLAG_LAYOUT_NO_LIMITS, PixelFormat.TRANSLUCENT,
    ).apply {
        gravity = Gravity.TOP or Gravity.START
        // 有瀏海的手機也要從最上面算起，圈才會對準。
        layoutInDisplayCutoutMode =
            if (Build.VERSION.SDK_INT >= 30) LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS else LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
    }

    private fun rounded(color: Int, radius: Int) = GradientDrawable().apply {
        setColor(color)
        cornerRadius = dp(radius).toFloat()
    }

    private fun dp(value: Int) = (value * density).toInt()

    private companion object {
        const val BUBBLE = 60

        /** 字幕大概佔畫面最上面這麼多。 */
        const val CAPTION_AREA = 0.18f
    }
}
