using System.Diagnostics;
using System.Reflection;

namespace Pf.ArchTests;

public sealed class BrandingTests
{
    [Fact]
    public void RepositoryFiles_UseCurrentProductName()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, ".git")) && !File.Exists(Path.Combine(root.FullName, ".git"))) root = root.Parent;
        Assert.NotNull(root);
        var start = new ProcessStartInfo("git") { WorkingDirectory = root.FullName, RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add("ls-files");
        start.ArgumentList.Add("-z");
        using var process = Process.Start(start)!;
        string paths = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        string obsoleteName = "Plot" + "forge";
        foreach (string path in paths.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            string fullPath = Path.Combine(root.FullName, path);
            if (!File.Exists(fullPath)) continue;
            Assert.False(path.Contains(obsoleteName, StringComparison.OrdinalIgnoreCase), path);
            byte[] bytes = File.ReadAllBytes(fullPath);
            if (bytes.Contains((byte)0)) continue;
            string content = System.Text.Encoding.UTF8.GetString(bytes);
            Assert.False(content.Contains(obsoleteName, StringComparison.OrdinalIgnoreCase), path);
        }
    }

    [Fact]
    public void AssemblyProduct_UsesGraphy()
    {
        Assert.Equal("Graphy", typeof(Pf.Core.Project).Assembly.GetCustomAttribute<AssemblyProductAttribute>()!.Product);
    }
}
