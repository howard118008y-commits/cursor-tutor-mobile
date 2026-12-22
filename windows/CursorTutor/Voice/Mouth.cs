using System.Runtime.InteropServices;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;

namespace CursorTutor.Voice;

/// <summary>把回答一句一句唸出來。電腦沒有這個語言的聲音時，照字數算時間，字幕一樣會走。</summary>
internal sealed class Mouth : IDisposable
{
    private readonly Action<string?> onSentence;
    private readonly Queue<string> waiting = [];
    private SpeechSynthesizer? synthesizer;
    private MediaPlayer? player;
    private CancellationTokenSource? session;

    public double Rate { get; set; } = 1.25;

    public bool IsSpeaking => session is not null;

    /// <param name="onSentence">開始唸每一句時呼叫。全部唸完時傳 null。</param>
    public Mouth(Action<string?> onSentence)
    {
        this.onSentence = onSentence;
        try
        {
            synthesizer = new SpeechSynthesizer();
            // 不要出現在 Windows 的播放控制裡，也不要被鍵盤的播放鍵影響。
            player = new MediaPlayer { AudioCategory = MediaPlayerAudioCategory.Speech };
            player.CommandManager.IsEnabled = false;
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or TypeLoadException or DllNotFoundException)
        {
            // 沒有媒體功能的 Windows（N 版），只顯示字幕。
            synthesizer = null;
        }
    }

    public void Say(IEnumerable<string> sentences)
    {
        foreach (var sentence in sentences) waiting.Enqueue(sentence);
        if (session is null && waiting.Count > 0) _ = Run(session = new CancellationTokenSource());
    }

    public void Stop()
    {
        waiting.Clear();
        session?.Cancel();
        session = null;
        try { player?.Pause(); } catch (COMException) { }
    }

    private async Task Run(CancellationTokenSource mine)
    {
        try
        {
            while (!mine.IsCancellationRequested && waiting.TryDequeue(out var sentence))
            {
                onSentence(sentence);
                var guess = TimeSpan.FromMilliseconds(700 + sentence.Length * 220 / Rate);
                if (!await Play(sentence, guess * 3 + TimeSpan.FromSeconds(4), mine.Token)) await Task.Delay(guess, mine.Token);
            }
            if (mine.IsCancellationRequested) return;
            session = null;
            onSentence(null);
        }
        catch (OperationCanceledException) { /* 使用者喊停 */ }
        finally { mine.Dispose(); }
    }

    /// <summary>唸不出來就回傳 false。</summary>
    private async Task<bool> Play(string sentence, TimeSpan patience, CancellationToken stop)
    {
        if (synthesizer is null || player is null || VoiceFor(sentence) is not { } voice) return false;
        var finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnEnded(MediaPlayer sender, object details) => finished.TrySetResult(true);
        void OnFailed(MediaPlayer sender, MediaPlayerFailedEventArgs details) => finished.TrySetResult(false);
        MediaSource? sound = null;
        try
        {
            synthesizer.Voice = voice;
            synthesizer.Options.SpeakingRate = Rate;
            var stream = await synthesizer.SynthesizeTextToStreamAsync(sentence).AsTask(stop);
            sound = MediaSource.CreateFromStream(stream, stream.ContentType);
            player.MediaEnded += OnEnded;
            player.MediaFailed += OnFailed;
            player.Source = sound;
            player.Play();
            return await finished.Task.WaitAsync(patience, stop);
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or ArgumentException or TimeoutException)
        {
            return false;
        }
        finally
        {
            player.MediaEnded -= OnEnded;
            player.MediaFailed -= OnFailed;
            // 被打斷時，下一句可能已經放進去了，不要把它拿掉。
            try { if (Equals(player.Source, sound)) player.Source = null; } catch (COMException) { }
            sound?.Dispose();
        }
    }

    /// <summary>中文一定要用中文的聲音，不然會跳過不唸。</summary>
    private static VoiceInformation? VoiceFor(string sentence)
    {
        var isChinese = sentence.Any(letter => letter is >= '\u4E00' and <= '\u9FFF') && !sentence.Any(letter => letter is >= '\u3040' and <= '\u30FF');
        if (!isChinese) return SpeechSynthesizer.DefaultVoice;
        return SpeechSynthesizer.AllVoices.FirstOrDefault(voice => voice.Language.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase))
            ?? SpeechSynthesizer.AllVoices.FirstOrDefault(voice => voice.Language.StartsWith("zh-CN", StringComparison.OrdinalIgnoreCase));
    }

    public void Dispose()
    {
        Stop();
        player?.Dispose();
        synthesizer?.Dispose();
    }
}
