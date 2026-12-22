using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;

namespace CursorTutor.Core;

/// <summary>連到模型。回答一收到就往外送，不用等全部寫完。</summary>
public sealed class LlmClient
{
    // 不跟著轉址走，鑰匙才不會被帶到別的網站。
    private static readonly HttpClient Http = new(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(15) }) { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(90);

    public async IAsyncEnumerable<string> Ask(LlmConfig config, IReadOnlyList<Turn> history, string question, Shot? shot, [EnumeratorCancellation] CancellationToken stop = default)
    {
        if (config.Problem is { } problem) throw new LlmException(problem);
        // 每收到一點就重新計時。對方一直不回，就放棄。
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timer.CancelAfter(Patience);
        using var response = await Guard(config, stop, () => Send(LlmFormat.Ask(config, history, question, shot), timer.Token));
        await using var stream = await Guard(config, stop, () => response.Content.ReadAsStreamAsync(timer.Token));
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (await Guard(config, stop, () => reader.ReadLineAsync(timer.Token).AsTask()) is { } line)
        {
            timer.CancelAfter(Patience);
            if (LlmFormat.TextIn(line) is { } text) yield return text;
        }
    }

    /// <summary>順便用來確認鑰匙對不對。</summary>
    public async Task<List<string>> Models(LlmConfig config)
    {
        if (!LlmConfig.IsSafeAddress(config.Endpoint)) throw new LlmException(LlmConfig.UnsafeAddress);
        using var timer = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var response = await Guard(config, default, () => Send(LlmFormat.ListModels(config), timer.Token));
        return LlmFormat.Models(await Guard(config, default, () => response.Content.ReadAsStringAsync(timer.Token)), config.Provider);
    }

    private static async Task<HttpResponseMessage> Send(LlmRequest request, CancellationToken cancel)
    {
        using var message = new HttpRequestMessage(request.Body is null ? HttpMethod.Get : HttpMethod.Post, request.Url);
        foreach (var (name, value) in request.Headers)
        {
            if (!message.Headers.TryAddWithoutValidation(name, value)) throw new LlmException("鑰匙裡有奇怪的字，請重新貼一次。");
        }
        if (request.Body is not null) message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
        var response = await Http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancel);
        if (response.IsSuccessStatusCode) return response;
        using (response) throw new LlmException(LlmFormat.Describe((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancel)));
    }

    /// <summary>把網路的錯誤換成看得懂的話。使用者自己喊停的不算錯誤。</summary>
    private static async Task<T> Guard<T>(LlmConfig config, CancellationToken stop, Func<Task<T>> work)
    {
        try { return await work(); }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { throw new LlmException(config.OfflineMessage); }
        catch (Exception error) when (error is HttpRequestException or IOException or FormatException or UriFormatException) { throw new LlmException(config.OfflineMessage); }
    }
}
