namespace WC3MapDeprotector.Tests;

public class ExtractPathPolicyTests
{
    [Fact]
    public void Resolves_nested_path_inside_root()
    {
        var root = Path.Combine(Path.GetTempPath(), "extract-root");

        Assert.True(ExtractPathPolicy.TryResolve(root, "discovered\\unit.mdx", out var path));
        Assert.StartsWith(Path.GetFullPath(root), path, StringComparison.InvariantCultureIgnoreCase);
    }

    [Theory]
    [InlineData("..\\outside.txt")]
    [InlineData("C:\\Windows\\file.txt")]
    [InlineData("\\absolute.txt")]
    public void Rejects_paths_outside_extraction_root(string path)
    {
        var root = Path.Combine(Path.GetTempPath(), "extract-root");

        Assert.False(ExtractPathPolicy.TryResolve(root, path, out _));
    }

    [Fact]
    public void Rejects_sibling_prefix_path()
    {
        var root = Path.Combine(Path.GetTempPath(), "extract-root");
        var sibling = Path.Combine(Path.GetTempPath(), "extract-root-other", "file.txt");

        Assert.False(ExtractPathPolicy.TryResolve(root, sibling, out _));
    }
}
