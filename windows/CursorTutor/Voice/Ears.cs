using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CursorTutor.Core;
using Windows.Globalization;
using Windows.Media.SpeechRecognition;

namespace CursorTutor.Voice;

/// <summary>這台電腦現在不能用說的。<see cref="SettingsPage"/> 是要去哪裡打開。</summary>
internal sealed class CannotHearException(string message, string? settingsPage = null) : Exception(message)
{
    public string? SettingsPage { get; } = settingsPage;
}

/// <summary>聽使用者說話。用 Windows 內建的語音辨識，說完停一下就會自己結束。</summary>
internal sealed class Ears
{
    private const int NeedsOnlineSpeech = unchecked((int)0x80045509), AccessDenied = unchecked((int)0x80070005), NoMicrophone = unchecked((int)0xC00DABE0);
    private SpeechRecognizer? current;

    /// <summary>回傳聽到的話。什麼都沒聽到就是空的。</summary>
    public async Task<string> Listen(Action<string> onHearing, CancellationToken stop)
    {
        var heard = "";
        SpeechRecognizer? recognizer = null;
        try
        {
            recognizer = new SpeechRecognizer(PickLanguage());
            recognizer.Timeouts.InitialSilenceTimeout = TimeSpan.FromSeconds(8);
            recognizer.Timeouts.EndSilenceTimeout = TimeSpan.FromSeconds(1.2);
            recognizer.HypothesisGenerated += (_, now) =>
            {
                heard = now.Hypothesis.Text;
                onHearing(heard);
            };
            var ready = await recognizer.CompileConstraintsAsync().AsTask(stop).WaitAsync(TimeSpan.FromSeconds(10), stop);
            if (ready.Status != SpeechRecognitionResultStatus.Success) throw new CannotHearException("這台電腦的語音辨識還沒準備好。", "ms-settings:regionlanguage");
            current = recognizer;
            // 語音辨識偶爾會一直不回報，等太久就自己收尾，不會永遠停在「正在聽」。
            var result = await recognizer.RecognizeAsync().AsTask(stop).WaitAsync(TimeSpan.FromSeconds(40), stop);
            return result.Status switch
            {
                SpeechRecognitionResultStatus.Success => string.IsNullOrWhiteSpace(result.Text) ? heard : result.Text,
                SpeechRecognitionResultStatus.MicrophoneUnavailable => throw new CannotHearException("找不到麥克風。", "ms-settings:sound"),
                SpeechRecognitionResultStatus.NetworkFailure => throw new CannotHearException("語音辨識連不上網路。"),
                _ => heard,
            };
        }
        catch (TimeoutException)
        {
            return heard;
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            throw error.HResult switch
            {
                NeedsOnlineSpeech => new CannotHearException("要先打開 Windows 的「線上語音辨識」。", "ms-settings:privacy-speech"),
                AccessDenied => new CannotHearException("Windows 沒有讓我用麥克風。", "ms-settings:privacy-microphone"),
                NoMicrophone => new CannotHearException("找不到麥克風。", "ms-settings:sound"),
                _ => new CannotHearException("這台電腦現在不能用說的。"),
            };
        }
        finally
        {
            current = null;
            try { recognizer?.Dispose(); } catch (Exception error) when (error is COMException or InvalidOperationException) { Debug.WriteLine(error.Message); }
        }
    }

    /// <summary>他又按了一下，代表說完了。</summary>
    public async void Finish()
    {
        try { if (current is { } recognizer) await recognizer.StopRecognitionAsync(); }
        catch (Exception error) when (error is COMException or InvalidOperationException or ObjectDisposedException) { Debug.WriteLine(error.Message); }
    }

    /// <summary>照 Windows 的顯示語言。沒有的話用語音設定裡的。</summary>
    private static Language PickLanguage()
    {
        var wanted = CultureInfo.CurrentUICulture;
        var available = SpeechRecognizer.SupportedTopicLanguages;
        bool SameLanguage(Language language) => new CultureInfo(language.LanguageTag).TwoLetterISOLanguageName == wanted.TwoLetterISOLanguageName;
        string Region(string tag) => tag.Split('-')[^1];
        return available.FirstOrDefault(language => SameLanguage(language) && Region(language.LanguageTag) == Region(wanted.Name))
            ?? available.FirstOrDefault(SameLanguage)
            ?? SpeechRecognizer.SystemSpeechLanguage;
    }
}
