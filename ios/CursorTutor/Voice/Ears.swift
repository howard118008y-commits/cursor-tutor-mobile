import AVFoundation
import Speech

/// 聽使用者說話。說完停 1.5 秒就會自己結束。
@MainActor
final class Ears {
    private let engine = AVAudioEngine()
    private var request: SFSpeechAudioBufferRecognitionRequest?
    private var task: SFSpeechRecognitionTask?
    private var silence: Task<Void, Never>?
    private var heard = ""
    private var onDone: ((String) -> Void)?

    static func askPermission() async -> Bool {
        let canRecognize = await withCheckedContinuation { continuation in
            SFSpeechRecognizer.requestAuthorization { continuation.resume(returning: $0 == .authorized) }
        }
        guard canRecognize else { return false }
        return await AVAudioApplication.requestRecordPermission()
    }

    /// `onDone` 收到空字串代表什麼都沒聽到。
    func listen(onHearing: @escaping (String) -> Void, onDone: @escaping (String) -> Void) throws {
        stop()
        guard let recognizer = SFSpeechRecognizer(locale: .current) ?? SFSpeechRecognizer(locale: Locale(identifier: "zh-TW")), recognizer.isAvailable else {
            throw LLMError(message: "這支手機現在不能用語音辨識，先用打字的。")
        }
        let session = AVAudioSession.sharedInstance()
        try session.setCategory(.playAndRecord, mode: .measurement, options: [.duckOthers, .defaultToSpeaker, .allowBluetoothHFP])
        try session.setActive(true, options: .notifyOthersOnDeactivation)

        let newRequest = SFSpeechAudioBufferRecognitionRequest()
        newRequest.shouldReportPartialResults = true
        newRequest.addsPunctuation = true
        request = newRequest
        heard = ""
        self.onDone = onDone

        let input = engine.inputNode
        let format = input.outputFormat(forBus: 0)
        guard format.sampleRate > 0, format.channelCount > 0 else { throw LLMError(message: "找不到麥克風。") }
        Self.connect(input, format: format, to: newRequest)
        engine.prepare()
        try engine.start()

        task = recognizer.recognitionTask(with: newRequest) { [weak self] result, error in
            let text = result?.bestTranscription.formattedString
            let isOver = error != nil || result?.isFinal == true
            Task { @MainActor [weak self] in
                guard let self, self.request === newRequest else { return }
                if let text, !text.isEmpty {
                    heard = text
                    onHearing(text)
                    waitForSilence(seconds: 1.5)
                }
                if isOver { finish() }
            }
        }
        waitForSilence(seconds: 8)
    }

    /// 聲音是在別的執行緒收進來的，不能綁在主執行緒。
    private nonisolated static func connect(_ input: AVAudioInputNode, format: AVAudioFormat, to request: SFSpeechAudioBufferRecognitionRequest) {
        input.installTap(onBus: 0, bufferSize: 1024, format: format) { buffer, _ in request.append(buffer) }
    }

    private func waitForSilence(seconds: Double) {
        silence?.cancel()
        silence = Task { [weak self] in
            try? await Task.sleep(for: .seconds(seconds))
            guard !Task.isCancelled else { return }
            self?.finish()
        }
    }

    /// 說完了，把聽到的送出去。
    func finish() {
        guard let onDone else { return }
        let text = heard
        stop()
        onDone(text)
    }

    func stop() {
        silence?.cancel()
        silence = nil
        onDone = nil
        if engine.isRunning { engine.stop() }
        if request != nil { engine.inputNode.removeTap(onBus: 0) }
        request?.endAudio()
        request = nil
        task?.cancel()
        task = nil
    }
}
