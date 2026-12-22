import CoreGraphics
import Foundation

/// 畫在截圖上的記號。位置都是 0 到 1，代表佔整張圖的比例。
nonisolated enum Mark: Equatable, Sendable {
    case region(isCircle: Bool, rect: CGRect, label: String)
    case arrow(from: CGPoint, to: CGPoint, label: String)
}

/// 模型的回答：要唸出來的話、要畫的圈、接下來可以問什麼。
nonisolated struct Answer: Equatable, Sendable {
    var spoken = ""
    var marks: [Mark] = []
    var next: [String] = []

    private static let tag = #"\[(CIRCLE|BOX|ARROW|NEXT):([^\]]*)\]"#
    private static let sentenceEnds: Set<Character> = ["。", "！", "？", "!", "?", "；", "\n"]

    /// `size` 是模型看到的圖有多大，它回答的座標是照這個大小。
    static func parse(_ text: String, size: CGSize) -> Answer {
        var answer = Answer(spoken: speakable(text))
        guard let regex = try? NSRegularExpression(pattern: tag, options: .caseInsensitive) else { return answer }
        for match in regex.matches(in: text, range: NSRange(text.startIndex..., in: text)) {
            guard let kindRange = Range(match.range(at: 1), in: text), let bodyRange = Range(match.range(at: 2), in: text) else { continue }
            let kind = text[kindRange].uppercased(), body = String(text[bodyRange])
            if kind == "NEXT" {
                answer.next += body.split { "|｜".contains($0) }.map { $0.trimmingCharacters(in: .whitespaces) }.filter { !$0.isEmpty }
            } else if let mark = mark(kind: kind, body: body, size: size) {
                answer.marks.append(mark)
            }
        }
        answer.next = Array(answer.next.prefix(3))
        return answer
    }

    private static func mark(kind: String, body: String, size: CGSize) -> Mark? {
        let parts = body.split(separator: ":", maxSplits: 1, omittingEmptySubsequences: false)
        let numbers = (parts.first ?? "").split(separator: ",").map { Double($0.trimmingCharacters(in: .whitespaces)) }
        guard numbers.count == 4, size.width > 0, size.height > 0, numbers.allSatisfy({ $0?.isFinite == true }) else { return nil }
        let label = parts.count > 1 ? String(parts[1].trimmingCharacters(in: .whitespaces).prefix(16)) : ""
        func x(_ value: Double) -> Double { min(max(value / size.width, 0), 1) }
        func y(_ value: Double) -> Double { min(max(value / size.height, 0), 1) }
        let (a, b, c, d) = (numbers[0]!, numbers[1]!, numbers[2]!, numbers[3]!)
        if kind == "ARROW" { return .arrow(from: CGPoint(x: x(a), y: y(b)), to: CGPoint(x: x(c), y: y(d)), label: label) }
        let rect = CGRect(x: x(a), y: y(b), width: x(a + c) - x(a), height: y(b + d) - y(b))
        return rect.width > 0 && rect.height > 0 ? .region(isCircle: kind == "CIRCLE", rect: rect, label: label) : nil
    }

    /// 可以唸的部分。還沒收完整的標記不會唸出來。
    static func speakable(_ text: String) -> String {
        var text = text.replacingOccurrences(of: tag, with: "", options: [.regularExpression, .caseInsensitive])
        if let open = text.lastIndex(of: "["), !text[open...].contains("]") { text = String(text[..<open]) }
        return text.filter { !"*#`".contains($0) }.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    /// 已經說完整的句子。邊收邊唸時，只唸到這裡。
    static func finishedSentences(_ text: String) -> String {
        let spoken = speakable(text)
        guard let end = spoken.lastIndex(where: sentenceEnds.contains) else { return "" }
        return String(spoken[...end])
    }

    static func sentences(_ text: String) -> [String] {
        var result: [String] = [], current = ""
        for character in text {
            current.append(character)
            if sentenceEnds.contains(character) {
                result.append(current)
                current = ""
            }
        }
        return (result + [current]).map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
            .filter { $0.contains { $0.isLetter || $0.isNumber } }
    }
}
