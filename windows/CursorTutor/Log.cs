using System.IO;

namespace CursorTutor;

/// <summary>只記程式哪裡出錯，不記你問了什麼、畫面上有什麼。</summary>
internal static class Log
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CursorTutor");

    public static void Write(Exception error)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var file = Path.Combine(Folder, "errors.txt");
            if (new FileInfo(file) is { Exists: true, Length: > 200_000 }) File.Delete(file);
            File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {error.GetType().Name} 0x{error.HResult:X8}\n{error.StackTrace}\n\n");
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException) { /* 記不下來就算了 */ }
    }
}
