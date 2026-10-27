namespace WC3MapDeprotector;

internal static class ExtractPathPolicy
{
    internal static bool TryResolve(string extractionRoot, string relativeOrAbsolutePath, out string resolvedPath)
    {
        resolvedPath = null;
        if (string.IsNullOrWhiteSpace(extractionRoot) || string.IsNullOrWhiteSpace(relativeOrAbsolutePath)) return false;
        if (relativeOrAbsolutePath.Length >= 2 && char.IsLetter(relativeOrAbsolutePath[0]) && relativeOrAbsolutePath[1] == ':') return false;
        if (relativeOrAbsolutePath.StartsWith('\\') || relativeOrAbsolutePath.StartsWith('/')) return false;
        if (Path.IsPathRooted(relativeOrAbsolutePath)) return false;

        try
        {
            var normalizedRelative = relativeOrAbsolutePath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            var root = Path.GetFullPath(extractionRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var candidate = Path.GetFullPath(Path.Combine(extractionRoot, normalizedRelative.TrimStart(Path.DirectorySeparatorChar)));
            if (!candidate.StartsWith(root, StringComparison.InvariantCultureIgnoreCase)) return false;
            resolvedPath = candidate;
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (NotSupportedException) { return false; }
        catch (IOException) { return false; }
        catch (System.Security.SecurityException) { return false; }
    }
}
