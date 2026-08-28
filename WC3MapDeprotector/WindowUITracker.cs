using Jot;
using System.Windows;

namespace WC3MapDeprotector
{
    public static class WindowUITracker
    {
            public static Tracker Tracker = new Tracker();

            static WindowUITracker()
            {
                Tracker.Configure<Window>()
                    .Id(w => w.Name)
                    .Properties(w => new { w.Height, w.Width, w.Left, w.Top, w.WindowState })
                    .PersistOn(nameof(Window.Closed));
            }
    }
}
