using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Captures screenshots of the Warcraft III window. C# port of War3AI's screenshot_capture.py.
    /// </summary>
    public class War3ScreenshotCapture
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private const int SW_RESTORE = 9;
        private const int SM_XVIRTUALSCREEN = 76;
        private const int SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78;
        private const int SM_CYVIRTUALSCREEN = 79;

        public string OutputDir { get; }

        public War3ScreenshotCapture(string outputDir = "screenshots")
        {
            OutputDir = outputDir;
            Directory.CreateDirectory(OutputDir);
        }

        private string GenerateFilename()
        {
            return $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
        }

        /// <summary>
        /// Captures the full virtual screen and crops it to the window's bounding rectangle.
        /// Most reliable option for fullscreen games / secondary monitors.
        /// </summary>
        public (Bitmap Image, string FilePath) CaptureWindow(IntPtr windowHandle, bool save = true)
        {
            if (windowHandle == IntPtr.Zero)
            {
                return (null, null);
            }

            if (IsIconic(windowHandle))
            {
                ShowWindow(windowHandle, SW_RESTORE);
            }

            if (!GetWindowRect(windowHandle, out var rect))
            {
                return (null, null);
            }

            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0)
            {
                return (null, null);
            }

            using var fullScreen = CaptureVirtualScreen();

            var cropLeft = Math.Max(0, rect.Left - GetSystemMetrics(SM_XVIRTUALSCREEN));
            var cropTop = Math.Max(0, rect.Top - GetSystemMetrics(SM_YVIRTUALSCREEN));
            var cropRight = Math.Min(fullScreen.Width, cropLeft + width);
            var cropBottom = Math.Min(fullScreen.Height, cropTop + height);

            if (cropLeft >= cropRight || cropTop >= cropBottom)
            {
                return (null, null);
            }

            var cropRect = new Rectangle(cropLeft, cropTop, cropRight - cropLeft, cropBottom - cropTop);
            var cropped = fullScreen.Clone(cropRect, fullScreen.PixelFormat);

            string filePath = null;
            if (save)
            {
                filePath = Path.Combine(OutputDir, GenerateFilename());
                cropped.Save(filePath, ImageFormat.Png);
            }

            return (cropped, filePath);
        }

        public Bitmap CaptureVirtualScreen()
        {
            var left = GetSystemMetrics(SM_XVIRTUALSCREEN);
            var top = GetSystemMetrics(SM_YVIRTUALSCREEN);
            var width = GetSystemMetrics(SM_CXVIRTUALSCREEN);
            var height = GetSystemMetrics(SM_CYVIRTUALSCREEN);

            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.CopyFromScreen(left, top, 0, 0, new Size(width, height));
            }
            return bitmap;
        }

        private int SystemInformation_VirtualScreenLeft() => GetSystemMetrics(SM_XVIRTUALSCREEN);
        private int SystemInformation_VirtualScreenTop() => GetSystemMetrics(SM_YVIRTUALSCREEN);

        public (int Left, int Top, int Right, int Bottom)? GetWindowBounds(IntPtr windowHandle)
        {
            if (windowHandle == IntPtr.Zero || !GetWindowRect(windowHandle, out var rect))
            {
                return null;
            }
            return (rect.Left, rect.Top, rect.Right, rect.Bottom);
        }
    }
}
