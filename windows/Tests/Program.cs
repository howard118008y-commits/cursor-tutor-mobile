// 不用開視窗就能檢查的規則。跟手機版檢查同樣的事。
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using CursorTutor.Core;

var failures = 0;
void Check(string name, bool passed)
{
    Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {name}");
    if (!passed) failures++;
}
bool Near(double a, double b) => Math.Abs(a - b) < 0.001;
LlmConfig Config(Provider provider, string? url = null) => new(provider, url ?? provider.BaseUrl, "key-123", "model-x");
var shot = new Shot([1, 2, 3], 720, 1568);

var answer = AnswerParser.Parse("點這裡。[CIRCLE:72,156.8,144,156.8:設定][NEXT:怎麼關掉|再講一次]", 720, 1568);
Check("把圈和話分開", answer.Spoken == "點這裡。" && answer.Marks is [Region { IsCircle: true, Label: "設定" } circle] && Near(circle.Left, .1) && Near(circle.Top, .1) && Near(circle.Width, .2) && answer.Next.SequenceEqual(["怎麼關掉", "再講一次"]));
answer = AnswerParser.Parse("看[BOX:600,0,500,100:右邊][CIRCLE:a,b,c,d:壞][CIRCLE:900,10,50,50:外面][CIRCLE:NaN,1,1,1:壞][ARROW:0,0,720,1568:]", 720, 1568);
Check("超出畫面的切掉，壞掉的不畫", answer.Marks is [Region box, Arrow] && Near(box.Left + box.Width, 1));
Check("邊收邊唸，不唸到標記", AnswerParser.FinishedSentences("先點設定。再點") == "先點設定。" && AnswerParser.Speakable("先點設定。再點聲音[CIRC") == "先點設定。再點聲音" && AnswerParser.FinishedSentences("還沒說完") == "" && AnswerParser.Sentences("先點設定。再點聲音！").SequenceEqual(["先點設定。", "再點聲音！"]));

var request = LlmFormat.Ask(Config(Provider.Claude), [new Turn("你好", "嗨")], "這是什麼", shot);
var body = JsonNode.Parse(request.Body!)!;
Check("Claude 的格式", request.Url == "https://api.anthropic.com/v1/messages" && request.Headers["x-api-key"] == "key-123" && !request.Headers.ContainsKey("Authorization")
    && body["messages"]!.AsArray().Count == 3 && (string?)body["messages"]![2]!["content"]![0]!["source"]!["data"] == "AQID" && ((string)body["system"]!).Contains("720 x 1568"));
Check("Claude 的串流", LlmFormat.TextIn("""data: {"type":"content_block_delta","delta":{"type":"text_delta","text":"你"}}""") == "你"
    && LlmFormat.TextIn("""data: {"type":"content_block_delta","delta":{"type":"thinking_delta","thinking":"想"}}""") is null && LlmFormat.TextIn("event: message_stop") is null);
request = LlmFormat.Ask(Config(Provider.Gpt), [], "這是什麼", shot);
body = JsonNode.Parse(request.Body!)!;
Check("GPT 和相容服務的格式", request.Url == "https://api.openai.com/v1/chat/completions" && request.Headers["Authorization"] == "Bearer key-123" && body["max_completion_tokens"] is not null
    && (string?)body["messages"]![0]!["role"] == "system" && (string?)body["messages"]![1]!["content"]![1]!["image_url"]!["url"] == "data:image/jpeg;base64,AQID"
    && JsonNode.Parse(LlmFormat.Ask(Config(Provider.Gemini), [], "?", shot).Body!)!["max_tokens"] is not null);
Check("GPT 的串流", LlmFormat.TextIn("""data: {"choices":[{"delta":{"content":"好"}}]}""") == "好" && LlmFormat.TextIn("""data: {"choices":[{"delta":{"content":null,"role":"assistant"}}]}""") is null
    && LlmFormat.TextIn("""data: {"choices":[]}""") is null && LlmFormat.TextIn("data: [DONE]") is null && LlmFormat.TextIn("data: 壞掉") is null);
Check("Gemini 用一千格的座標", Prompt.System(Provider.Gemini, 720, 1568).Contains("寬 1000") && !Prompt.System(Provider.Gpt, 720, 1568).Contains("寬 1000"));

foreach (var good in new[] { "https://api.openai.com/v1", "http://192.168.1.5:11434/v1", "http://10.0.2.2:8000", "http://172.20.0.3/v1", "http://localhost:1234", "http://my-mac.local:1234/v1", "http://127.0.0.1:8000/v1" })
    Check($"可以連 {good}", LlmConfig.IsSafeAddress(good));
foreach (var bad in new[] { "http://example.com/v1", "http://8.8.8.8", "ftp://192.168.1.5", "http://192.168.1.5@evil.com", "http://192.168.1.5.evil.com", "192.168.1.5", "http://172.32.0.1", "http://010.0.0.1", "http://evil.com\\.local", "http://10.0.0.1\n", "" })
    Check($"不能連 {bad.Trim()}", !LlmConfig.IsSafeAddress(bad));

Check("缺什麼就說什麼", Config(Provider.Claude).Problem is null && (Config(Provider.Gpt) with { Key = " " }).Problem == "請先貼上 GPT 的鑰匙" && Config(Provider.Custom).Problem == "請先填網址"
    && (Config(Provider.Custom, "http://192.168.0.2:11434/v1") with { Key = "" }).Problem is null && (Config(Provider.OpenRouter) with { Model = "" }).Problem == "請先選一個模型");
Check("錯誤說成人話", LlmFormat.Describe(401, "{}") == "鑰匙不對或過期了，請重新貼一次。" && LlmFormat.Describe(429, """{"error":{"code":"insufficient_quota","message":"x"}}""").Contains("額度用完")
    && LlmFormat.Describe(429, """{"error":{"type":"rate_limit_error","message":"slow down"}}""").Contains("太快") && LlmFormat.Describe(404, "not json").Contains("換一個") && LlmFormat.Describe(529, "").Contains("在忙")
    && LlmFormat.Describe(400, """[{"error":{"code":400,"message":"API key not valid. Please pass a valid API key.","status":"INVALID_ARGUMENT"}}]""").Contains("鑰匙不對") && LlmFormat.Describe(400, "[]").Contains("沒有成功"));
Check("模型清單只留能看圖聊天的", LlmFormat.Models("""{"data":[{"id":"gpt-6.2-sol"},{"id":"gpt-image-2"},{"id":"text-embedding-3"},{"id":"gpt-6.2-astra"},{"id":"gpt-4o-transcribe"}]}""", Provider.Gpt).SequenceEqual(["gpt-6.2-sol", "gpt-6.2-astra"])
    && LlmFormat.Models("""{"data":[{"id":"models/gemini-3.8-flash"},{"id":"models/embedding-001"}]}""", Provider.Gemini).SequenceEqual(["gemini-3.8-flash"]) && LlmFormat.Models("oops", Provider.Custom).Count == 0);

// 真的連線：正常、中途斷線、轉址、喊停。
using var server = new HttpListener();
server.Prefixes.Add("http://127.0.0.1:18431/");
server.Start();
var redirected = false;
_ = Task.Run(async () =>
{
    while (server.IsListening)
    {
        var context = await server.GetContextAsync();
        _ = Task.Run(async () =>
        {
            var path = context.Request.Url!.AbsolutePath;
            try
            {
                if (path.StartsWith("/elsewhere")) redirected = true;
                if (path.StartsWith("/move")) { context.Response.StatusCode = 302; context.Response.RedirectLocation = "http://127.0.0.1:18431/elsewhere"; }
                else if (path.StartsWith("/bad")) { context.Response.StatusCode = 401; }
                else
                {
                    context.Response.SendChunked = true;
                    foreach (var piece in new[] { "點", "這裡。" })
                    {
                        await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes($"data: {{\"choices\":[{{\"delta\":{{\"content\":\"{piece}\"}}}}]}}\n\n"));
                        await context.Response.OutputStream.FlushAsync();
                    }
                    if (path.StartsWith("/slow")) await Task.Delay(5000);
                }
                context.Response.Close();
            }
            catch (Exception) { /* 測試故意中斷的 */ }
        });
    }
});
async Task<string> Collect(string path, int cancelAfter = -1, int port = 18431)
{
    using var stop = new CancellationTokenSource(cancelAfter);
    var text = "";
    try { await foreach (var piece in new LlmClient().Ask(Config(Provider.Custom, $"http://127.0.0.1:{port}/{path}"), [], "?", shot, stop.Token)) text += piece; }
    catch (LlmException error) { return $"{text}|{error.Message}"; }
    catch (OperationCanceledException) { return $"{text}|喊停"; }
    return text;
}
Check("收得到串流", await Collect("ok") == "點這裡。");
// 講到一半網路斷掉。
var plug = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 18432);
plug.Start();
_ = Task.Run(async () =>
{
    using var caller = await plug.AcceptTcpClientAsync();
    var stream = caller.GetStream();
    _ = await stream.ReadAtLeastAsync(new byte[4096], 1);
    await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nContent-Length: 9999\r\n\r\ndata: {\"choices\":[{\"delta\":{\"content\":\"點\"}}]}\n\n"u8.ToArray());
    await Task.Delay(300);
});
Check("中途斷線會說", (await Collect("cut", port: 18432)).EndsWith("|連不上你填的網址，看一下那台電腦有沒有開。"));
Check("鑰匙錯會說", await Collect("bad") == "|鑰匙不對或過期了，請重新貼一次。");
Check("轉址不跟過去", (await Collect("move")).StartsWith('|') && !redirected);
Check("喊停馬上停", await Collect("slow", 700) == "點這裡。|喊停");
Check("沒開的電腦會說", (await new LlmClient().Models(Config(Provider.Custom, "http://127.0.0.1:18499/v1")).ContinueWith(task => task.Exception?.InnerException?.Message)) == "連不上你填的網址，看一下那台電腦有沒有開。");
server.Stop();

// 連真的廠商，用一把假鑰匙。網址和錯誤說明都對，才會說「鑰匙不對」。不會花到錢。
if (args.Contains("--live"))
{
    foreach (var provider in new[] { Provider.Claude, Provider.Gpt, Provider.Gemini, Provider.OpenRouter })
    {
        var reply = "";
        var model = provider.DefaultModel.Length > 0 ? provider.DefaultModel : "openai/gpt-5";
        try { await foreach (var piece in new LlmClient().Ask(new LlmConfig(provider, provider.BaseUrl, "not-a-real-key", model), [], "hi", null)) reply += piece; }
        catch (LlmException error) { reply = error.Message; }
        Check($"連得到真的 {provider.Title}（{reply}）", reply == "鑰匙不對或過期了，請重新貼一次。");
    }
}

Console.WriteLine(failures == 0 ? "全部通過" : $"{failures} 項沒過");
return failures;
