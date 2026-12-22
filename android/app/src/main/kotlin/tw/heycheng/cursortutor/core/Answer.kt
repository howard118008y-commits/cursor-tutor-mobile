package tw.heycheng.cursortutor.core

/** 畫在螢幕上的記號。位置都是 0 到 1，代表佔整個螢幕的比例。 */
sealed interface Mark {
    val label: String

    data class Region(
        val isCircle: Boolean, val left: Float, val top: Float, val width: Float, val height: Float, override val label: String,
    ) : Mark

    data class Arrow(val fromX: Float, val fromY: Float, val toX: Float, val toY: Float, override val label: String) : Mark
}

/** 模型的回答：要唸出來的話、要畫的圈、接下來可以問什麼。 */
data class Answer(val spoken: String, val marks: List<Mark>, val next: List<String>)

object AnswerParser {
    private val tag = Regex("\\[(CIRCLE|BOX|ARROW|NEXT):([^\\]]*)]", RegexOption.IGNORE_CASE)
    private val sentenceEnd = Regex("[。！？!?；\n]")

    /** [width]、[height] 是模型看到的圖有多大，它回答的座標是照這個大小。 */
    fun parse(text: String, width: Int, height: Int): Answer {
        val marks = mutableListOf<Mark>()
        val next = mutableListOf<String>()
        for (match in tag.findAll(text)) {
            val body = match.groupValues[2]
            when (val kind = match.groupValues[1].uppercase()) {
                "NEXT" -> next += body.split("|", "｜").map(String::trim).filter(String::isNotEmpty)
                else -> mark(kind, body, width.toFloat(), height.toFloat())?.let(marks::add)
            }
        }
        return Answer(speakable(text), marks, next.take(3))
    }

    private fun mark(kind: String, body: String, width: Float, height: Float): Mark? {
        val numbers = body.substringBefore(":").split(",").map { it.trim().toFloatOrNull() ?: return null }
        val label = body.substringAfter(":", "").trim().take(16)
        if (numbers.size != 4 || width <= 0 || height <= 0 || numbers.any { !it.isFinite() }) return null
        val (a, b, c, d) = numbers
        fun x(value: Float) = (value / width).coerceIn(0f, 1f)
        fun y(value: Float) = (value / height).coerceIn(0f, 1f)
        if (kind == "ARROW") return Mark.Arrow(x(a), y(b), x(c), y(d), label)
        val left = x(a)
        val top = y(b)
        val region = Mark.Region(kind == "CIRCLE", left, top, x(a + c) - left, y(b + d) - top, label)
        return region.takeIf { it.width > 0 && it.height > 0 }
    }

    /** 可以唸的部分。還沒收完整的標記不會唸出來。 */
    fun speakable(text: String): String {
        val withoutTags = text.replace(tag, "")
        val openTag = withoutTags.lastIndexOf('[').takeIf { it >= 0 && withoutTags.indexOf(']', it) < 0 }
        return (openTag?.let(withoutTags::take) ?: withoutTags).replace(Regex("[*#`]"), "").trim()
    }

    /** 已經說完整的句子。邊收邊唸時，只唸到這裡。 */
    fun finishedSentences(text: String): String {
        val spoken = speakable(text)
        val end = sentenceEnd.findAll(spoken).lastOrNull()?.range?.last ?: return ""
        return spoken.take(end + 1)
    }

    fun sentences(text: String): List<String> =
        Regex("[^。！？!?；\n]+[。！？!?；]*").findAll(text).map { it.value.trim() }.filter { it.any(Char::isLetterOrDigit) }.toList()
}
