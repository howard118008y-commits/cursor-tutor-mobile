import AppIntents
import UIKit

/// 給「捷徑」用的動作。配合「拍攝螢幕截圖」和「背面輕點」，在任何 App 裡敲兩下就能問。
struct AskTutorIntent: AppIntent {
    static let title: LocalizedStringResource = "拿截圖問助教"
    static let description = IntentDescription("把剛拍的螢幕截圖交給游標助教，馬上開始聽你問。")
    static let openAppWhenRun = true

    @Parameter(title: "螢幕截圖", supportedContentTypes: [.image])
    var screenshot: IntentFile

    static var parameterSummary: some ParameterSummary { Summary("拿\(\.$screenshot)問助教") }

    @MainActor
    func perform() async throws -> some IntentResult {
        guard let image = UIImage(data: screenshot.data) else { throw LLMError(message: "這張圖打不開，再拍一次。") }
        Tutor.shared.receive(image, thenListen: true)
        return .result()
    }
}
