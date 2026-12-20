// [职责] 统一用户数据根目录：系统盘兼容旧 AppData，非系统盘安装随程序保存，支持启动参数覆盖。
// [测试] --unittest UserDataPaths
namespace InkEngine;

public static class UserDataPaths
{
    internal const string PortableDirectoryName = "InkTeach-data";
    private static readonly string LegacyRoaming = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InkTeach");
    private static readonly string LegacyLocal = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InkTeach");
    private static string _customRoot;

    public static string RoamingRoot => _customRoot ?? LegacyRoaming;
    public static string LocalRoot => _customRoot ?? LegacyLocal;
    internal static bool HasCustomRoot => _customRoot != null;

    /// <summary>只在进程启动时选择目录；渲染和保存路径只读取已经确定的根。</summary>
    internal static string Configure(string explicitRoot, bool allowAutomatic)
    {
        _customRoot = null;
        if (!string.IsNullOrWhiteSpace(explicitRoot))
        {
            _customRoot = PrepareRoot(explicitRoot);
            return null;
        }
        if (!allowAutomatic || !OperatingSystem.IsWindows()) return null;

        string programDir = AppContext.BaseDirectory;
        if (!ShouldUsePortableDirectory(Path.GetPathRoot(programDir), Path.GetPathRoot(Environment.SystemDirectory)))
            return null;

        string target = Path.Combine(programDir, PortableDirectoryName);
        try { _customRoot = PrepareRoot(target); }
        catch (Exception ex)
        {
            Console.WriteLine($"数据目录：{target} 不可写，使用原配置目录：{ex.Message}");
            return "程序所在磁盘的配置目录不可写，本次使用原系统配置目录";
        }

        try { CopyInitialConfiguration(LegacyRoaming, _customRoot); }
        catch (Exception ex)
        {
            Console.WriteLine($"数据目录：旧配置复制未完成，原文件仍保留：{ex.Message}");
            return "旧配置复制未完成，原文件仍保留，可在设置中导入配置";
        }
        return null;
    }

    internal static bool ShouldUsePortableDirectory(string programRoot, string systemRoot)
        => !string.IsNullOrWhiteSpace(programRoot) && !string.IsNullOrWhiteSpace(systemRoot)
            && !string.Equals(programRoot, systemRoot, StringComparison.OrdinalIgnoreCase);

    private static string PrepareRoot(string directory)
    {
        string root = Path.GetFullPath(directory);
        UpdateInstall.EnsurePlainPath(root);
        Directory.CreateDirectory(root);
        // 实测当前用户能写；不使用固定文件名，也不删除已经存在的任何文件。
        string probe = Path.Combine(root, ".write-test-" + Guid.NewGuid().ToString("N"));
        using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
        return root;
    }

    /// <summary>首次使用非系统盘目录时复制设置及 Profile，保留已有数据和旧目录。</summary>
    internal static void CopyInitialConfiguration(string sourceRoot, string targetRoot)
    {
        string marker = Path.Combine(targetRoot, ".configuration-migrated-v1");
        if (File.Exists(marker) || string.Equals(sourceRoot, targetRoot, StringComparison.OrdinalIgnoreCase)) return;
        UpdateInstall.EnsurePlainPath(sourceRoot);
        UpdateInstall.EnsurePlainPath(targetRoot);
        CopyIfMissing(Path.Combine(sourceRoot, "settings.json"), Path.Combine(targetRoot, "settings.json"));
        CopyIfMissing(Path.Combine(sourceRoot, "install-language.txt"), Path.Combine(targetRoot, "install-language.txt"));

        string profiles = Path.Combine(sourceRoot, "profiles");
        UpdateInstall.EnsurePlainPath(profiles);
        if (Directory.Exists(profiles))
        {
            foreach (string path in Directory.EnumerateFiles(profiles, "*.inkprofile.json"))
                CopyIfMissing(path, Path.Combine(targetRoot, "profiles", Path.GetFileName(path)));
            CopyIfMissing(Path.Combine(profiles, "active.txt"), Path.Combine(targetRoot, "profiles", "active.txt"));
        }
        using (new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
    }

    private static void CopyIfMissing(string source, string destination)
    {
        if (!File.Exists(source) || File.Exists(destination)) return;
        UpdateInstall.EnsurePlainPath(source);
        UpdateInstall.EnsurePlainPath(destination);
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        string part = destination + ".copy-" + Guid.NewGuid().ToString("N");
        bool created = false;
        try
        {
            using (var output = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                using var input = File.OpenRead(source);
                input.CopyTo(output);
            }
            File.Move(part, destination);
        }
        finally
        {
            if (created && File.Exists(part)) File.Delete(part);
        }
    }
}
