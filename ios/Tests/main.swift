// 上線前的自動檢查。只測規則，不需要打開 App。
import CoreGraphics
import Foundation

var failureCount = 0
func check(_ name: String, _ isOK: Bool) {
    print(isOK ? "PASS" : "FAIL", name)
    if !isOK { failureCount += 1 }
}

let size = CGSize(width: 720, height: 1568)
let answer = Answer.parse("點這裡。[CIRCLE:72,156.8,144,156.8:設定][NEXT:怎麼關掉|再講一次]", size: size)
check("把圈和話分開", answer.spoken == "點這裡。" && answer.next == ["怎麼關掉", "再講一次"])
if case .region(let isCircle, let rect, let label)? = answer.marks.first {
    check("圈的位置", isCircle && abs(rect.minX - 0.1) < 0.001 && abs(rect.minY - 0.1) < 0.001 && abs(rect.width - 0.2) < 0.001 && label == "設定")
} else {
    check("圈的位置", false)
}
let edge = Answer.parse("看[BOX:600,0,500,100:右邊][CIRCLE:a,b,c,d:壞][CIRCLE:900,10,50,50:外面][ARROW:0,0,720,1568:]", size: size)
check("超出畫面的切掉，壞掉的不畫", edge.marks.count == 2)
check("沒有圖就不畫", Answer.parse("嗨[CIRCLE:1,1,5,5:x]", size: .zero).marks.isEmpty)
check("只唸說完的句子", Answer.finishedSentences("先點設定。再點") == "先點設定。" && Answer.finishedSentences("還沒說完").isEmpty)
check("不唸到標記", Answer.speakable("先點設定。再點聲音[CIRC") == "先點設定。再點聲音")
check("分句", Answer.sentences("先點設定。再點聲音！") == ["先點設定。", "再點聲音！"])

func config(_ provider: Provider, base: String? = nil, key: String = "key-123", model: String = "model-x") -> LLMConfig {
    LLMConfig(provider: provider, baseURL: base ?? provider.baseURL, key: key, model: model)
}
func body(_ request: URLRequest) -> [String: Any] {
    (try? JSONSerialization.jsonObject(with: request.httpBody ?? Data())) as? [String: Any] ?? [:]
}
let shot = Shot(jpeg: Data([1, 2, 3]), size: size)
let claude = try LLMFormat.ask(config(.claude), history: [Turn(question: "你好", answer: "嗨")], question: "這是什麼", shot: shot)
check("Claude 網址和鑰匙", claude.url?.absoluteString == "https://api.anthropic.com/v1/messages" && claude.value(forHTTPHeaderField: "x-api-key") == "key-123" && claude.value(forHTTPHeaderField: "Authorization") == nil)
check("Claude 內容", (body(claude)["messages"] as? [Any])?.count == 3 && (body(claude)["system"] as? String)?.contains("720 x 1568") == true)
let gpt = try LLMFormat.ask(config(.gpt), history: [], question: "這是什麼", shot: shot)
check("GPT 網址和鑰匙", gpt.url?.absoluteString == "https://api.openai.com/v1/chat/completions" && gpt.value(forHTTPHeaderField: "Authorization") == "Bearer key-123")
check("GPT 內容", body(gpt)["max_completion_tokens"] != nil && String(decoding: gpt.httpBody ?? Data(), as: UTF8.self).contains("data:image/jpeg;base64,AQID"))
let gemini = try LLMFormat.ask(config(.gemini), history: [], question: "?", shot: shot)
check("Gemini 用一千格", body(gemini)["max_tokens"] != nil && String(decoding: gemini.httpBody ?? Data(), as: UTF8.self).contains("寬 1000"))
check("沒有鑰匙的服務", try LLMFormat.ask(config(.custom, base: "http://192.168.0.2:11434/v1/", key: ""), history: [], question: "?", shot: nil).value(forHTTPHeaderField: "Authorization") == nil)

check("讀 Claude 串流", try LLMFormat.text(in: #"data: {"type":"content_block_delta","delta":{"type":"text_delta","text":"你"}}"#) == "你")
check("不唸思考過程", try LLMFormat.text(in: #"data: {"type":"content_block_delta","delta":{"type":"thinking_delta","thinking":"想"}}"#) == nil)
check("讀 GPT 串流", try LLMFormat.text(in: #"data: {"choices":[{"delta":{"content":"好"}}]}"#) == "好")
check("串流雜訊", try ["data: [DONE]", "event: x", "", #"data: {"choices":[]}"#, #"data: {"choices":[{"delta":{"content":null}}]}"#].allSatisfy { try LLMFormat.text(in: $0) == nil })
check("串流中途出錯", (try? LLMFormat.text(in: #"data: {"error":{"message":"Overloaded"}}"#)) == nil)

for good in ["https://api.openai.com/v1", "http://192.168.1.5:11434/v1", "http://10.0.2.2:8000", "http://172.20.0.3/v1", "http://localhost:1234", "http://my-mac.local:1234/v1"] {
    check("可以連 \(good)", LLMConfig.isSafeAddress(good))
}
for bad in ["http://example.com/v1", "http://8.8.8.8", "ftp://192.168.1.5", "http://192.168.1.5@evil.com", "http://192.168.1.5.evil.com", "192.168.1.5", "http://172.32.0.1", ""] {
    check("不能連 \(bad)", !LLMConfig.isSafeAddress(bad))
}
check("缺什麼就說什麼", config(.claude).problem == nil && config(.gpt, key: " ").problem == "請先貼上 GPT 的鑰匙" && config(.custom).problem == "請先填網址" && config(.openRouter, model: "").problem == "請先選一個模型")
check("錯誤說成人話", LLMFormat.describe(code: 401, body: "{}").contains("鑰匙") && LLMFormat.describe(code: 429, body: #"{"error":{"code":"insufficient_quota"}}"#).contains("額度") && LLMFormat.describe(code: 404, body: "x").contains("換一個") && LLMFormat.describe(code: 400, body: #"[{"error":{"code":400,"message":"API key not valid. Please pass a valid API key."}}]"#).contains("鑰匙"))
check("模型清單", LLMFormat.models(in: #"{"data":[{"id":"gpt-6.2-sol"},{"id":"gpt-image-2"},{"id":"text-embedding-3"}]}"#, provider: .gpt) == ["gpt-6.2-sol"] && LLMFormat.models(in: "oops", provider: .custom).isEmpty)

print(failureCount == 0 ? "全部通過" : "有 \(failureCount) 項沒通過")
exit(failureCount == 0 ? 0 : 1)
