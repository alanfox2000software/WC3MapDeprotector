using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WC3MapDeprotector.War3AI
{
    /// <summary>
    /// Detects and manages the running Warcraft III process. C# port of War3AI's process_detector.py.
    /// </summary>
    public class War3ProcessDetector
    {
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindowW(string lpClassName, string lpWindowName);

        public static readonly string[] WarcraftProcessNames = new[]
        {
            "war3",
            "Warcraft III",
            "w3c",
            "warcraft3"
        };

        public static readonly string[] WarcraftWindowTitles = new[]
        {
            "Warcraft III",
            "war3",
            "Warcraft"
        };

        public string ProcessName { get; }

        public War3ProcessDetector(string processName)
        {
            ProcessName = processName;
        }

        public bool IsRunning()
        {
            using var proc = GetProcess();
            return proc != null;
        }

        public Process GetProcess()
        {
            try
            {
                var processes = Process.GetProcessesByName(ProcessName);
                if (processes.Length == 0)
                {
                    return null;
                }

                var matched = processes[0];
                for (var i = 1; i < processes.Length; i++)
                {
                    try { processes[i].Dispose(); } catch { }
                }
                return matched;
            }
            catch
            {
                return null;
            }
        }

        public class ProcessInfo
        {
            public int PID;
            public string Name;
            public string Status;
            public double MemoryMB;
            public DateTime StartTime;
        }

        public ProcessInfo GetProcessInfo()
        {
            using var proc = GetProcess();
            if (proc == null)
            {
                return null;
            }

            try
            {
                return new ProcessInfo
                {
                    PID = proc.Id,
                    Name = proc.ProcessName,
                    Status = proc.Responding ? "running" : "not responding",
                    MemoryMB = proc.WorkingSet64 / 1024.0 / 1024.0,
                    StartTime = proc.StartTime
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Finds the top-level window handle for the process, trying common Warcraft III window titles.
        /// </summary>
        public IntPtr GetWindowHandle()
        {
            var titlesToTry = new List<string> { ProcessName, ProcessName.Replace(".exe", "") };
            titlesToTry.AddRange(WarcraftWindowTitles);

            using (var proc = GetProcess())
            {
                if (proc != null && proc.MainWindowHandle != IntPtr.Zero)
                {
                    return proc.MainWindowHandle;
                }
            }

            foreach (var title in titlesToTry.Distinct())
            {
                var handle = FindWindowW(null, title);
                if (handle != IntPtr.Zero)
                {
                    return handle;
                }
            }

            return IntPtr.Zero;
        }

        public bool IsWindowMinimized(IntPtr handle)
        {
            return handle != IntPtr.Zero && IsIconic(handle);
        }

        public static List<string> GetAllRunningProcesses()
        {
            try
            {
                var processes = Process.GetProcesses();
                try
                {
                    return processes.Select(x => x.ProcessName).Distinct().OrderBy(x => x).ToList();
                }
                finally
                {
                    foreach (var proc in processes)
                    {
                        try { proc.Dispose(); } catch { }
                    }
                }
            }
            catch
            {
                return new List<string>();
            }
        }
    }
}
