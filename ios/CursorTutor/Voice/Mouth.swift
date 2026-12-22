import AVFoundation

/// 把回答一句一句唸出來。
@MainActor
final class Mouth: NSObject, AVSpeechSynthesizerDelegate {
    var rate = 1.25
    /// 開始唸一句時傳入那一句，全部唸完傳入 nil。
    var onSentence: ((String?) -> Void)?
    private let synthesizer = AVSpeechSynthesizer()
    private var waiting: Set<ObjectIdentifier> = []

    override init() {
        super.init()
        synthesizer.delegate = self
    }

    var isSpeaking: Bool { !waiting.isEmpty }

    func say(_ sentences: [String]) {
        if waiting.isEmpty {
            // 剛剛可能在錄音，切回播放，聲音才會從喇叭正常出來。
            try? AVAudioSession.sharedInstance().setCategory(.playback, mode: .spokenAudio, options: .duckOthers)
            try? AVAudioSession.sharedInstance().setActive(true)
        }
        for sentence in sentences {
            let utterance = AVSpeechUtterance(string: sentence)
            utterance.voice = Self.voice(for: sentence)
            // 蘋果的數字不是倍數：0.5 是正常，往上加一點就快很多。
            utterance.rate = Float(0.5 + (rate - 1) * 0.17)
            waiting.insert(ObjectIdentifier(utterance))
            synthesizer.speak(utterance)
        }
    }

    func stop() {
        waiting = []
        synthesizer.stopSpeaking(at: .immediate)
        onSentence?(nil)
    }

    /// 有中文字就用台灣的聲音，其他照手機的語言。
    private static func voice(for text: String) -> AVSpeechSynthesisVoice? {
        let isChinese = text.unicodeScalars.contains { (0x4E00...0x9FFF).contains($0.value) }
        let language = isChinese ? "zh-TW" : AVSpeechSynthesisVoice.currentLanguageCode()
        let voices = AVSpeechSynthesisVoice.speechVoices().filter { $0.language == language }
        return voices.first { $0.quality == .premium } ?? voices.first { $0.quality == .enhanced } ?? AVSpeechSynthesisVoice(language: language)
    }

    nonisolated func speechSynthesizer(_ synthesizer: AVSpeechSynthesizer, didStart utterance: AVSpeechUtterance) {
        let id = ObjectIdentifier(utterance), text = utterance.speechString
        Task { @MainActor in if waiting.contains(id) { onSentence?(text) } }
    }

    nonisolated func speechSynthesizer(_ synthesizer: AVSpeechSynthesizer, didFinish utterance: AVSpeechUtterance) {
        let id = ObjectIdentifier(utterance)
        Task { @MainActor in
            guard waiting.remove(id) != nil, waiting.isEmpty else { return }
            onSentence?(nil)
        }
    }
}
