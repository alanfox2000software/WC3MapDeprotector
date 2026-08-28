namespace WC3MapDeprotector;

public static class UserSettings
{
    static UserSettings()
    {
        CorrectPaths();
    }            

    public static string WC3ExePath
    {
        get
        {
            return Properties.Settings.Default.WC3ExePath;
        }
        set
        {
            if (Properties.Settings.Default.WC3ExePath == value)
            {
                return;
            }

            Properties.Settings.Default.WC3ExePath = value;
            Properties.Settings.Default.Save();
        }
    }

    public static string WorldEditExePath
    {
        get
        {
            return Properties.Settings.Default.WorldEditExePath;
        }
        set
        {
            if (Properties.Settings.Default.WorldEditExePath == value)
            {
                return;
            }

            Properties.Settings.Default.WorldEditExePath = value;
            Properties.Settings.Default.Save();
        }
    }

    public static string WC3LocalFilesPath
    {
        get
        {
            var executableDirectory = Path.GetDirectoryName(WC3ExePath);
            if (string.Equals(Path.GetFileName(executableDirectory), "x86_64", StringComparison.InvariantCultureIgnoreCase) ||
                string.Equals(Path.GetFileName(executableDirectory), "x86", StringComparison.InvariantCultureIgnoreCase))
            {
                return Path.GetDirectoryName(executableDirectory);
            }

            return executableDirectory;
        }
    }

    public static string LastInputMapPath
    {
        get => Properties.Settings.Default.LastInputMapPath;
        set
        {
            if (Properties.Settings.Default.LastInputMapPath == value)
            {
                return;
            }

            Properties.Settings.Default.LastInputMapPath = value ?? "";
            Properties.Settings.Default.Save();
        }
    }

    public static string LastOutputMapPath
    {
        get => Properties.Settings.Default.LastOutputMapPath;
        set
        {
            if (Properties.Settings.Default.LastOutputMapPath == value)
            {
                return;
            }

            Properties.Settings.Default.LastOutputMapPath = value ?? "";
            Properties.Settings.Default.Save();
        }
    }

    public static bool AutoLaunchGame
    {
        get => Properties.Settings.Default.AutoLaunchGame;
        set
        {
            if (Properties.Settings.Default.AutoLaunchGame == value)
            {
                return;
            }

            Properties.Settings.Default.AutoLaunchGame = value;
            Properties.Settings.Default.Save();
        }
    }

    private static void CorrectPaths()
    {
        var directories = new List<string>() { Path.GetDirectoryName(WorldEditExePath), Path.GetDirectoryName(WC3ExePath) }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.InvariantCultureIgnoreCase)
            .ToList();
        var settings = Properties.Settings.Default;
        var changed = false;

        foreach (var directory in directories)
        {
            var wc3ExePath = Path.Combine(directory, "Warcraft III.exe");
            if (File.Exists(wc3ExePath) && !File.Exists(settings.WC3ExePath))
            {
                settings.WC3ExePath = wc3ExePath;
                changed = true;
            }

            var worldEditPath = Path.Combine(directory, "World Editor.exe");
            if (File.Exists(worldEditPath) && !File.Exists(settings.WorldEditExePath))
            {
                settings.WorldEditExePath = worldEditPath;
                changed = true;
            }
        }

        if (changed)
        {
            settings.Save();
        }
    }
}
