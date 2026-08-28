using System.Runtime.InteropServices;

namespace WC3MapDeprotector
{
    public static class Win32Api
    {
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);

        public static void SendCtrlS()
        {
            const uint keyUp = 0x0002;
            keybd_event(0x11, 0, 0, UIntPtr.Zero);
            keybd_event(0x53, 0, 0, UIntPtr.Zero);
            keybd_event(0x53, 0, keyUp, UIntPtr.Zero);
            keybd_event(0x11, 0, keyUp, UIntPtr.Zero);
        }
    }
}