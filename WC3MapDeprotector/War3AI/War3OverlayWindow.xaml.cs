using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Lightweight, transparent, click-through capable in-game HUD overlay
    /// for Warcraft III Hellhalt TD. Displays live Prophet unit recommendations,
    /// Level 1 opener advice, and wave counter matchups directly above the game viewport.
    /// </summary>
    public partial class War3OverlayWindow : Window
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;

        public bool IsClickThroughLocked { get; private set; }

        public void SetClickThroughLock(bool locked)
        {
            var helper = new System.Windows.Interop.WindowInteropHelper(this);
            if (helper.Handle == IntPtr.Zero) return;

            IsClickThroughLocked = locked;
            var exStyle = GetWindowLong(helper.Handle, GWL_EXSTYLE);
            if (locked)
            {
                SetWindowLong(helper.Handle, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT);
                btnOverlayLock.Content = "🔒 Locked";
                btnOverlayLock.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#991B1B"));
            }
            else
            {
                SetWindowLong(helper.Handle, GWL_EXSTYLE, exStyle & ~WS_EX_TRANSPARENT);
                btnOverlayLock.Content = "🔓 Lock";
                btnOverlayLock.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B"));
            }
        }

        private void btnOverlayLock_Click(object sender, RoutedEventArgs e)
        {
            SetClickThroughLock(!IsClickThroughLocked);
        }

        public Action OnScanRequested { get; set; }
        private ProphetRollRecommendation _currentRecommendation;
        private int _currentWave = 1;

        public War3OverlayWindow()
        {
            InitializeComponent();
        }

        public void SnapToWarcraftWindow(IntPtr war3Hwnd)
        {
            if (war3Hwnd == IntPtr.Zero)
            {
                return;
            }

            if (GetWindowRect(war3Hwnd, out var rect))
            {
                var width = rect.Right - rect.Left;
                if (width > 200)
                {
                    Left = rect.Left + Math.Max(10, (width - (int)Width) / 2);
                    Top = Math.Max(20, rect.Top + 10);
                }
            }
        }

        public void UpdateRecommendation(ProphetRollRecommendation recommendation, int activeWave = 1)
        {
            _currentRecommendation = recommendation;
            _currentWave = Math.Clamp(activeWave, 1, 35);

            if (recommendation == null)
            {
                tbOverlayVerdict.Text = "No Prophet roll analyzed yet. Press F9 or 'Scan' in game.";
                bdVerdict.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B"));
                icOverlaySlots.ItemsSource = null;
                tbOverlayWaveAdvice.Text = "Wave advice ready on Prophet detection.";
                return;
            }

            tbOverlayVerdict.Text = recommendation.RerollVerdict;
            if (recommendation.RecommendReroll)
            {
                bdVerdict.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#7F1D1D"));
            }
            else if (recommendation.BestOpener != null)
            {
                bdVerdict.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#14532D"));
            }
            else
            {
                bdVerdict.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B"));
            }

            icOverlaySlots.ItemsSource = recommendation.Slots;

            // Wave Matchup Text
            var waveInfo = HellhaltWaveMatrix.GetWave(_currentWave);
            tbWaveTag.Text = $"Wave {_currentWave}: {waveInfo.CreepName}";

            var counters = new List<string>();
            foreach (var slot in recommendation.Slots)
            {
                if (slot.Stats == null) continue;
                var mult = HellhaltWaveMatrix.GetDamageMultiplier(slot.Stats.DamageType, waveInfo.ArmorType);
                if (mult >= 1.49)
                {
                    counters.Add($"{slot.UnitName} ({slot.Stats.DamageType}: {mult:P0})");
                }
            }

            if (counters.Count > 0)
            {
                tbOverlayWaveAdvice.Text = $"Wave {_currentWave} ({waveInfo.ArmorType} armor): Strong counters -> {string.Join(", ", counters)}";
            }
            else
            {
                tbOverlayWaveAdvice.Text = $"Wave {_currentWave} ({waveInfo.ArmorType} armor / {waveInfo.AttackType} dmg) - Recommended hold value: ~{waveInfo.RecommendedHoldValue} gold";
            }
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void btnOverlayScan_Click(object sender, RoutedEventArgs e)
        {
            OnScanRequested?.Invoke();
        }

        private void btnOverlayCopy_Click(object sender, RoutedEventArgs e)
        {
            if (_currentRecommendation == null)
            {
                return;
            }

            try
            {
                Clipboard.SetText(_currentRecommendation.SummaryText);
            }
            catch
            {
                // Clipboard access race conditions in Windows
            }
        }

        private void btnOverlayClose_Click(object sender, RoutedEventArgs e)
        {
            Hide();
        }
    }
}
