using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using CursorTutor.Core;

namespace CursorTutor.Screen;

/// <summary>滑鼠所在的那個螢幕。位置和大小都是實際像素。</summary>
internal sealed record Display(Native.Rect Bounds, Native.Rect Work, double Scale)
{
    /// <summary>模型看得最清楚的大小。再大它自己會縮小，座標就對不上了。</summary>
    private const int LongestSide = 1568;

    public static Display UnderCursor()
    {
        var (_, bounds, work, scale) = Native.MonitorUnderCursor();
        return new Display(bounds, work, scale);
    }

    /// <summary>拍下這個螢幕。只有使用者發問時才會用到。</summary>
    public Task<Shot> Capture() => Task.Run(() =>
    {
        try
        {
            using var full = new Bitmap(Bounds.Width, Bounds.Height, PixelFormat.Format32bppRgb);
            using (var graphics = Graphics.FromImage(full)) graphics.CopyFromScreen(Bounds.Left, Bounds.Top, 0, 0, full.Size, CopyPixelOperation.SourceCopy);
            var ratio = Math.Min(1.0, (double)LongestSide / Math.Max(full.Width, full.Height));
            var size = new Size(Math.Max(1, (int)(full.Width * ratio)), Math.Max(1, (int)(full.Height * ratio)));
            using var small = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb);
            using (var graphics = Graphics.FromImage(small))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.DrawImage(full, new Rectangle(Point.Empty, size));
            }
            using var file = new MemoryStream();
            using var quality = new EncoderParameters(1) { Param = [new EncoderParameter(Encoder.Quality, 85L)] };
            small.Save(file, ImageCodecInfo.GetImageEncoders().First(codec => codec.FormatID == ImageFormat.Jpeg.Guid), quality);
            return new Shot(file.ToArray(), size.Width, size.Height);
        }
        catch (Exception error) when (error is Win32Exception or ExternalException or ArgumentException)
        {
            // 鎖定畫面、系統問「要不要允許變更」的時候，Windows 不准任何程式截圖。
            throw new LlmException("現在的畫面不能截圖，回到桌面再問一次。");
        }
    });
}
