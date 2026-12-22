using System.Windows.Threading;
using CursorTutor.Core;
using CursorTutor.Data;
using CursorTutor.Screen;
using CursorTutor.Views;
using CursorTutor.Voice;

namespace CursorTutor;

/// <summary>按了快捷鍵就聽你說話、看螢幕、回答、畫圈。全部都在畫面那條執行緒上跑，等待的部分不會卡住。</summary>
internal sealed class Tutor : IDisposable
{
    private enum State { Idle, Listening, Thinking, Speaking }

    private const int MaxHistory = 8;
    private readonly Settings settings;
    private readonly Action openSettings;
    private readonly LlmClient client = new();
    private readonly List<Turn> history = [];
    private readonly Stage stage = new();
    private readonly Ears ears = new();
    private readonly Mouth mouth;
    private readonly AskBox askBox;
    private readonly DispatcherTimer tidy = new();
    private Display display = Display.UnderCursor();
    private CancellationTokenSource? working;
    private IReadOnlyList<string> nextQuestions = [];
    private State state = State.Idle;

    public Tutor(Settings settings, Action openSettings)
    {
        this.settings = settings;
        this.openSettings = openSettings;
        mouth = new Mouth(OnSentence);
        askBox = new AskBox(Ask);
        tidy.Tick += (_, _) => { tidy.Stop(); if (state == State.Idle) stage.Clear(); };
        // 畫面變了，照舊位置畫的圈就不準了。
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    }

    /// <summary>用說的問。正在聽就送出，正在回答就停止。</summary>
    public void Talk()
    {
        if (state == State.Listening) ears.Finish();
        else if (state != State.Idle) Stop();
        else _ = Listen();
    }

    /// <summary>打字問。</summary>
    public void Type() => OpenAskBox(null);

    public void Stop()
    {
        tidy.Stop();
        working?.Cancel();
        working = null;
        nextQuestions = [];
        state = State.Idle;
        mouth.Stop();
        askBox.Hide();
        stage.Clear();
    }

    private void OpenAskBox(string? message)
    {
        Stop();
        askBox.Open(Display.UnderCursor(), message);
    }

    /// <summary>開始一件新的事，前一件馬上停掉。</summary>
    private CancellationToken Begin(State newState)
    {
        Stop();
        working = new CancellationTokenSource();
        state = newState;
        display = Display.UnderCursor();
        stage.Use(display);
        return working.Token;
    }

    private async Task Listen()
    {
        var stop = Begin(State.Listening);
        stage.ShowBuddy(System.Windows.Media.Color.FromRgb(0xEF, 0x44, 0x44));
        stage.SetCaption("正在聽…");
        try
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            var question = await ears.Listen(text => dispatcher.BeginInvoke(() => { if (!stop.IsCancellationRequested) stage.SetCaption(text); }), stop);
            stop.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(question)) Tell("沒聽到聲音，再按一次快捷鍵。");
            else Ask(question);
        }
        catch (OperationCanceledException) { /* 使用者喊停 */ }
        catch (CannotHearException error)
        {
            if (stop.IsCancellationRequested) return;
            // 不能用說的，就先讓他用打的，不要讓他白按。
            OpenAskBox(error.SettingsPage is null ? $"{error.Message}先用打的問。" : $"{error.Message}到「{(error.SettingsPage.EndsWith("speech", StringComparison.Ordinal) ? "設定 → 隱私權與安全性 → 語音" : error.SettingsPage.EndsWith("microphone", StringComparison.Ordinal) ? "設定 → 隱私權與安全性 → 麥克風" : "設定")}」打開。現在先用打的問。");
        }
        catch (Exception error)
        {
            if (stop.IsCancellationRequested) return;
            Log.Write(error);
            OpenAskBox("這台電腦現在不能用說的，先用打的問。");
        }
    }

    public async void Ask(string question)
    {
        var stop = Begin(State.Thinking);
        try
        {
            var config = settings.Config();
            if (config.Problem is { } problem)
            {
                openSettings();
                throw new LlmException($"{problem}。");
            }
            // 等自己的視窗真的從螢幕上消失，才不會拍到自己。
            await Task.Run(() => { Native.DwmFlush(); Native.DwmFlush(); Native.DwmFlush(); }, stop);
            var shot = await display.Capture();
            stop.ThrowIfCancellationRequested();
            stage.SetCaption(question);
            stage.ShowBuddy(System.Windows.Media.Color.FromRgb(0x8B, 0x5C, 0xF6), isPulsing: true);

            var text = "";
            var spokenLength = 0;
            mouth.Rate = settings.SpeechRate;
            await foreach (var piece in client.Ask(config, history.ToList(), question, shot, stop))
            {
                text += piece;
                // 說完一句就先唸，不用等全部寫完。
                var ready = AnswerParser.FinishedSentences(text);
                if (ready.Length <= spokenLength) continue;
                Speak(ready[spokenLength..]);
                spokenLength = ready.Length;
            }
            stop.ThrowIfCancellationRequested();
            var grid = config.Provider.UsesThousandGrid;
            var answer = AnswerParser.Parse(text, grid ? 1000 : shot.Width, grid ? 1000 : shot.Height);
            if (string.IsNullOrWhiteSpace(answer.Spoken) && answer.Marks.Count == 0) throw new LlmException("模型沒有回答，再問一次看看。");
            stage.ShowMarks(answer.Marks);
            nextQuestions = answer.Next;
            if (answer.Spoken.Length > spokenLength) Speak(answer.Spoken[spokenLength..]);
            history.Add(new Turn(question, answer.Spoken.Length > 0 ? answer.Spoken : "（圈給你看了）"));
            if (history.Count > MaxHistory) history.RemoveAt(0);
            working = null;
            if (!mouth.IsSpeaking) FinishTalking();
        }
        catch (OperationCanceledException) { /* 使用者喊停 */ }
        catch (LlmException error)
        {
            if (!stop.IsCancellationRequested) Tell(error.Message, 6);
        }
        catch (Exception error)
        {
            Log.Write(error);
            if (!stop.IsCancellationRequested) Tell("出了點問題，再試一次。", 6);
        }
    }

    private void Speak(string text)
    {
        var sentences = AnswerParser.Sentences(text);
        if (sentences.Count == 0) return;
        if (state != State.Speaking) stage.ShowBuddy(Look.Talking);
        state = State.Speaking;
        mouth.Say(sentences);
    }

    /// <summary>唸到哪一句，字幕就顯示哪一句。</summary>
    private void OnSentence(string? sentence)
    {
        if (state != State.Speaking) return;
        if (sentence is not null) stage.SetCaption(sentence);
        else if (working is null) FinishTalking();
    }

    private void FinishTalking()
    {
        state = State.Idle;
        stage.SetCaption(null);
        stage.ShowChoices(nextQuestions, Ask);
        nextQuestions = [];
        // 圈多留一下，讓他有時間找到。
        TidyAfter(12);
    }

    /// <summary>用字幕說一句話，過幾秒自己收掉。</summary>
    public void Tell(string message, double seconds = 3.5)
    {
        Stop();
        stage.Use(Display.UnderCursor());
        stage.SetCaption(message);
        TidyAfter(seconds);
    }

    private void TidyAfter(double seconds)
    {
        tidy.Stop();
        tidy.Interval = TimeSpan.FromSeconds(seconds);
        tidy.Start();
    }

    private void OnDisplayChanged(object? sender, EventArgs details) => askBox.Dispatcher.BeginInvoke(Stop);

    public void Dispose()
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        Stop();
        mouth.Dispose();
        stage.Close();
    }
}
