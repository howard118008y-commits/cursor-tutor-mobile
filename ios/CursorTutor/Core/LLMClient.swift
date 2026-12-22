import Foundation

/// 連到模型。回答一收到就往外送，不用等全部寫完。
nonisolated final class LLMClient: NSObject, URLSessionTaskDelegate, Sendable {
    func ask(_ config: LLMConfig, history: [Turn], question: String, shot: Shot?) -> AsyncThrowingStream<String, Error> {
        AsyncThrowingStream { continuation in
            let task = Task {
                do {
                    if let problem = config.problem { throw LLMError(message: problem) }
                    let request = try LLMFormat.ask(config, history: history, question: question, shot: shot)
                    let (bytes, response) = try await URLSession.shared.bytes(for: request, delegate: self)
                    let code = (response as? HTTPURLResponse)?.statusCode ?? 0
                    guard (200..<300).contains(code) else {
                        var body = Data()
                        for try await byte in bytes.prefix(20_000) { body.append(byte) }
                        throw LLMError(message: LLMFormat.describe(code: code, body: String(decoding: body, as: UTF8.self)))
                    }
                    for try await line in bytes.lines {
                        if let text = try LLMFormat.text(in: line) { continuation.yield(text) }
                    }
                    continuation.finish()
                } catch {
                    continuation.finish(throwing: Self.readable(error, provider: config.provider))
                }
            }
            continuation.onTermination = { _ in task.cancel() }
        }
    }

    /// 順便用來確認鑰匙對不對。
    func models(_ config: LLMConfig) async throws -> [String] {
        do {
            let (data, response) = try await URLSession.shared.data(for: LLMFormat.listModels(config), delegate: self)
            let code = (response as? HTTPURLResponse)?.statusCode ?? 0
            let body = String(decoding: data, as: UTF8.self)
            guard (200..<300).contains(code) else { throw LLMError(message: LLMFormat.describe(code: code, body: body)) }
            return LLMFormat.models(in: body, provider: config.provider)
        } catch {
            throw Self.readable(error, provider: config.provider)
        }
    }

    private static func readable(_ error: Error, provider: Provider) -> Error {
        if error is LLMError || error is CancellationError || (error as? URLError)?.code == .cancelled { return error }
        return LLMError(message: provider == .custom ? "連不上你填的網址，看一下那台電腦有沒有開。" : "連不上 \(provider.title)，看一下網路。")
    }

    /// 不跟著轉址走，鑰匙才不會被帶到別的網站。
    func urlSession(
        _ session: URLSession, task: URLSessionTask, willPerformHTTPRedirection response: HTTPURLResponse, newRequest request: URLRequest
    ) async -> URLRequest? { nil }
}
