import Observation
import UIKit

/// 整個流程：收到截圖 → 聽他問 → 問模型 → 唸出來、圈在截圖上。
@Observable
final class Tutor {
    enum State { case idle, listening, thinking, speaking }

    /// 捷徑也要用同一個。
    static let shared = Tutor()

    let settings = Settings()
    private(set) var state = State.idle
    private(set) var picture: UIImage?
    private(set) var marks: [Mark] = []
    private(set) var next: [String] = []
    private(set) var caption = ""
    private(set) var isProblem = false

    private var shot: Shot?
    private var history: [Turn] = []
    private var answering: Task<Void, Never>?
    private let client = LLMClient()
    private let ears = Ears()
    private let mouth = Mouth()

    private init() {
        mouth.onSentence = { [weak self] sentence in self?.follow(sentence) }
    }

    // MARK: - 截圖

    func receive(_ image: UIImage, thenListen: Bool) {
        stop()
        let newShot = Self.shrink(image)
        shot = newShot
        picture = newShot.flatMap { UIImage(data: $0.jpeg) } ?? image
        // 換了一張圖，前面圈的位置就不算數了，但聊過的話還記得。
        if thenListen { listen() } else { say("有看到了。你想問什麼？") }
    }

    func removePicture() {
        stop()
        picture = nil
        shot = nil
        history = []
    }

    /// 太大的圖傳得慢又貴，縮到模型看得清楚的大小就好。
    private static func shrink(_ image: UIImage) -> Shot? {
        let pixels = CGSize(width: image.size.width * image.scale, height: image.size.height * image.scale)
        let ratio = min(1, 1568 / max(pixels.width, pixels.height, 1))
        let size = CGSize(width: (pixels.width * ratio).rounded(.down), height: (pixels.height * ratio).rounded(.down))
        let format = UIGraphicsImageRendererFormat()
        format.scale = 1
        format.opaque = true
        let small = UIGraphicsImageRenderer(size: size, format: format).image { _ in image.draw(in: CGRect(origin: .zero, size: size)) }
        return small.jpegData(compressionQuality: 0.82).map { Shot(jpeg: $0, size: size) }
    }

    // MARK: - 使用者的動作

    func tapMain() {
        switch state {
        case .idle: listen()
        case .listening: ears.finish()
        case .thinking, .speaking: stop()
        }
    }

    func listen() {
        stop()
        Task {
            guard await Ears.askPermission() else { return complain("還沒開麥克風或語音辨識的權限。到「設定」開，或用打字的。") }
            do {
                state = .listening
                caption = "正在聽…"
                try ears.listen { [weak self] in
                    self?.caption = $0
                } onDone: { [weak self] text in
                    guard let self else { return }
                    if text.isEmpty { complain("沒聽到聲音，再按一次。") } else { ask(text) }
                }
            } catch {
                complain((error as? LLMError)?.message ?? "麥克風打不開，再按一次。")
            }
        }
    }

    func ask(_ question: String) {
        stop()
        state = .thinking
        caption = question
        answering = Task { await answer(question) }
    }

    func stop() {
        answering?.cancel()
        answering = nil
        ears.stop()
        state = .idle
        mouth.stop()
        marks = []
        next = []
        caption = ""
        isProblem = false
    }

    // MARK: - 回答

    private func answer(_ question: String) async {
        let config = settings.config
        var text = "", spokenCount = 0
        mouth.rate = settings.speechRate
        do {
            for try await piece in client.ask(config, history: history, question: question, shot: shot) {
                try Task.checkCancellation()
                text += piece
                // 說完一句就先唸，不用等全部寫完。
                let ready = Answer.finishedSentences(text)
                if ready.count > spokenCount {
                    speak(String(ready.dropFirst(spokenCount)))
                    spokenCount = ready.count
                }
            }
            try Task.checkCancellation()
            let size = config.provider.usesThousandGrid ? CGSize(width: 1000, height: 1000) : shot?.size ?? .zero
            let answer = Answer.parse(text, size: size)
            guard !answer.spoken.isEmpty else { throw LLMError(message: "模型沒有回答，再問一次看看。") }
            if picture != nil { marks = answer.marks }
            next = answer.next
            history = Array((history + [Turn(question: question, answer: answer.spoken)]).suffix(8))
            answering = nil
            speak(String(answer.spoken.dropFirst(spokenCount)))
            // 唸完就停在最後一句，讓他還看得到。
            if !mouth.isSpeaking { state = .idle }
        } catch {
            guard !Task.isCancelled else { return }
            complain((error as? LLMError)?.message ?? "沒有成功，請再試一次。")
        }
    }

    private func speak(_ text: String) {
        let sentences = Answer.sentences(text)
        guard !sentences.isEmpty else { return }
        state = .speaking
        mouth.say(sentences)
    }

    /// 唸到哪一句，字幕就顯示哪一句。
    private func follow(_ sentence: String?) {
        guard state == .speaking else { return }
        if let sentence { caption = sentence } else if answering == nil { state = .idle }
    }

    private func say(_ text: String) {
        isProblem = false
        caption = text
    }

    private func complain(_ message: String) {
        state = .idle
        caption = message
        isProblem = true
    }

    // MARK: - 自動測試

    func runTestIfAsked() {
        #if DEBUG
        let environment = ProcessInfo.processInfo.environment
        if let base = environment["TUTOR_BASE"] {
            settings.choose(.custom)
            settings.save(LLMConfig(provider: .custom, baseURL: base, key: "test-key", model: "test-model"))
        }
        if let path = environment["TUTOR_IMAGE"], let image = UIImage(contentsOfFile: path) { receive(image, thenListen: false) }
        if let question = environment["TUTOR_ASK"] { ask(question) }
        #endif
    }
}
