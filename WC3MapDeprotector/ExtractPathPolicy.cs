namespace WC3MapDeprotector;

internal static class ExtractPathPolicy
{
    internal static bool TryResolve(string extractionRoot, string relativeOrAbsolutePath, out string resolvedPath)
    {
        resolvedPath = null;
        if (string.IsNullOrWhiteSpace(extractionRoot) || string.IsNullOrWhiteSpace(relativeOrAbsolutePath)) return false;
        if (Path.IsPathRooted(relativeOrAbsolutePath)) return false;

        try
        {
            var root = Path.GetFullPath(extractionRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var candidate = Path.GetFullPath(Path.Combine(extractionRoot, relativeOrAbsolutePath.TrimStart('\\', '/')));
            if (!candidate.StartsWith(root, StringComparison.InvariantCultureIgnoreCase)) return false;
            resolvedPath = candidate;
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (NotSupportedException) { return false; }
    }
}
