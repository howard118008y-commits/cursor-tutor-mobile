using System.Globalization;
using System.Text.RegularExpressions;

namespace CursorTutor.Core;

/// <summary>畫在螢幕上的記號。位置都是 0 到 1，代表佔整個螢幕的比例。</summary>
public abstract record Mark(string Label);

public sealed record Region(bool IsCircle, double Left, double Top, double Width, double Height, string Label) : Mark(Label);

public sealed record Arrow(double FromX, double FromY, double ToX, double ToY, string Label) : Mark(Label);

/// <summary>模型的回答：要唸出來的話、要畫的圈、接下來可以問什麼。</summary>
public sealed record Answer(string Spoken, IReadOnlyList<Mark> Marks, IReadOnlyList<string> Next);

public static class AnswerParser
{
    private static readonly Regex Tag = new(@"\[(CIRCLE|BOX|ARROW|NEXT):([^\]]*)\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly char[] SentenceEnds = ['。', '！', '？', '!', '?', '；', '\n'];

    /// <param name="width">模型看到的圖有多寬，它回答的座標是照這個大小。</param>
    /// <param name="height">模型看到的圖有多高。</param>
    public static Answer Parse(string text, double width, double height)
    {
        var marks = new List<Mark>();
        var next = new List<string>();
        foreach (Match match in Tag.Matches(text))
        {
            var kind = match.Groups[1].Value.ToUpperInvariant();
            var body = match.Groups[2].Value;
            if (kind == "NEXT") next.AddRange(body.Split(['|', '｜'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
            else if (ParseMark(kind, body, width, height) is { } mark) marks.Add(mark);
        }
        return new Answer(Speakable(text), marks, next.Take(3).ToList());
    }

    private static Mark? ParseMark(string kind, string body, double width, double height)
    {
        var colon = body.IndexOf(':');
        var label = colon < 0 ? "" : body[(colon + 1)..].Trim();
        if (label.Length > 16) label = label[..16];
        var pieces = (colon < 0 ? body : body[..colon]).Split(',');
        if (pieces.Length != 4 || width <= 0 || height <= 0) return null;
        var numbers = new double[4];
        for (var index = 0; index < 4; index++)
        {
            if (!double.TryParse(pieces[index].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[index]) || !double.IsFinite(numbers[index])) return null;
        }
        double X(double value) => Math.Clamp(value / width, 0, 1);
        double Y(double value) => Math.Clamp(value / height, 0, 1);
        if (kind == "ARROW") return new Arrow(X(numbers[0]), Y(numbers[1]), X(numbers[2]), Y(numbers[3]), label);
        double left = X(numbers[0]), top = Y(numbers[1]);
        double wide = X(numbers[0] + numbers[2]) - left, high = Y(numbers[1] + numbers[3]) - top;
        return wide > 0 && high > 0 ? new Region(kind == "CIRCLE", left, top, wide, high, label) : null;
    }

    /// <summary>可以唸的部分。還沒收完整的標記不會唸出來。</summary>
    public static string Speakable(string text)
    {
        var spoken = Tag.Replace(text, "");
        var open = spoken.LastIndexOf('[');
        if (open >= 0 && spoken.IndexOf(']', open) < 0) spoken = spoken[..open];
        return Regex.Replace(spoken, "[*#`]", "").Trim();
    }

    /// <summary>已經說完整的句子。邊收邊唸時，只唸到這裡。</summary>
    public static string FinishedSentences(string text)
    {
        var spoken = Speakable(text);
        return spoken[..(spoken.LastIndexOfAny(SentenceEnds) + 1)];
    }

    public static List<string> Sentences(string text) =>
        Regex.Matches(text, "[^。！？!?；\n]+[。！？!?；]*").Select(match => match.Value.Trim()).Where(sentence => sentence.Any(char.IsLetterOrDigit)).ToList();
}
