using System.Security.Cryptography;
using System.Text.Json;

namespace WindowsIsoDebomber;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0) { ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); return 0; }
        if (args[0] is "--help" or "-h") { Console.WriteLine("Usage: debomber inspect <mounted-media-dir> [--out report.json]\n       debomber backup <source> <backup-dir>\n       debomber --self-test"); return 0; }
        if (args[0] == "--self-test") return SelfTests.Run();
        try
        {
            return args[0] switch
            {
                "inspect" when args.Length >= 2 => Inspect(args),
                "backup" when args.Length >= 3 => Backup(args[1], args[2]),
                _ => throw new ArgumentException("Invalid command. Use --help.")
            };
        }
        catch (Exception ex) { Console.Error.WriteLine($"Error: {ex.Message}"); return 2; }
    }

    internal static int Inspect(string[] args)
    {
        var report = Inspector.Inspect(args[1]);
        var json = JsonSerializer.Serialize(report, JsonOptions);
        var outIndex = Array.IndexOf(args, "--out");
        if (outIndex >= 0 && outIndex + 1 < args.Length) File.WriteAllText(args[outIndex + 1], json);
        else Console.WriteLine(json);
        return report.IsWindowsMedia ? 0 : 3;
    }

    internal static int Backup(string source, string destination)
    {
        var target = BackupService.CopyWithHash(source, destination);
        Console.WriteLine($"Backup created: {target}");
        return 0;
    }

    internal static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
}

public sealed record InspectionReport(string Source, DateTimeOffset InspectedUtc, bool IsWindowsMedia, string[] Findings, FileFingerprint[] Targets, BuildProfileMatch Profile);
public sealed record FileFingerprint(string RelativePath, long Length, string Sha256);
public sealed record BuildProfileMatch(string Name, string Status, string Detail);

public static class Inspector
{
    private static readonly string[] TargetPaths = ["sources/boot.wim", "sources/install.wim", "sources/install.esd", "boot/boot.sdi", "bootmgr", "efi/microsoft/boot/bootmgfw.efi"];
    public static InspectionReport Inspect(string root)
    {
        root = Path.GetFullPath(root);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
        var found = TargetPaths.Where(p => File.Exists(Path.Combine(root, p.Replace('/', Path.DirectorySeparatorChar)))).Select(p => Fingerprint(root, p)).ToArray();
        var media = File.Exists(Path.Combine(root, "setup.exe")) && Directory.Exists(Path.Combine(root, "sources"));
        var findings = new List<string>();
        findings.Add(media ? "Windows installation media layout detected." : "This does not look like mounted/extracted Windows installation media.");
        findings.Add("Inspection is read-only. No binary modifications were attempted.");
        var profile = ProfileCatalog.Match(found);
        return new(root, DateTimeOffset.UtcNow, media, findings.ToArray(), found, profile);
    }
    private static FileFingerprint Fingerprint(string root, string relative)
    {
        var full = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        using var sha = SHA256.Create(); using var stream = File.OpenRead(full);
        return new(relative, stream.Length, Convert.ToHexString(sha.ComputeHash(stream)));
    }
}

public static class ProfileCatalog
{
    // A profile is only "verified" when all listed hashes match source binaries obtained from that exact build.
    // No Build 10074 binary hashes are bundled because they have not been independently validated.
    public static BuildProfileMatch Match(IEnumerable<FileFingerprint> targets) =>
        new("No verified patch profile", "unverified", "Build 10074 signatures and boot behavior have not been validated. The tool will not patch binaries.");
}

public static class BackupService
{
    public static string CopyWithHash(string source, string backupDirectory)
    {
        if (!File.Exists(source)) throw new FileNotFoundException("Source file was not found.", source);
        Directory.CreateDirectory(backupDirectory);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        var target = Path.Combine(Path.GetFullPath(backupDirectory), $"{Path.GetFileName(source)}.{stamp}.bak");
        File.Copy(source, target, false);
        if (!HashesEqual(source, target)) { File.Delete(target); throw new IOException("Backup hash verification failed."); }
        return target;
    }
    private static bool HashesEqual(string a, string b)
    {
        using var sha = SHA256.Create();
        using var sa = File.OpenRead(a); using var sb = File.OpenRead(b);
        return CryptographicOperations.FixedTimeEquals(sha.ComputeHash(sa), sha.ComputeHash(sb));
    }
}

public sealed class MainForm : Form
{
    private readonly TextBox path = new() { Dock = DockStyle.Top, PlaceholderText = "Mounted or extracted Windows ISO folder" };
    private readonly TextBox report = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, Font = new Font("Consolas", 9) };
    public MainForm()
    {
        Text = "Windows ISO Debomber — inspection mode"; Width = 900; Height = 600;
        var inspect = new Button { Text = "Inspect", Dock = DockStyle.Top };
        inspect.Click += (_, _) => { try { report.Text = JsonSerializer.Serialize(Inspector.Inspect(path.Text), Program.JsonOptions); } catch (Exception ex) { report.Text = ex.Message; } };
        Controls.Add(report); Controls.Add(inspect); Controls.Add(path);
    }
}

internal static class SelfTests
{
    internal static int Run()
    {
        var temp = Path.Combine(Path.GetTempPath(), "wid-selftest-" + Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(Path.Combine(temp, "sources")); File.WriteAllText(Path.Combine(temp, "setup.exe"), "fixture"); File.WriteAllText(Path.Combine(temp, "sources", "boot.wim"), "fixture");
            var result = Inspector.Inspect(temp);
            if (!result.IsWindowsMedia || result.Targets.Length != 1) throw new InvalidOperationException("Inspector fixture failed.");
            var backup = BackupService.CopyWithHash(Path.Combine(temp, "setup.exe"), Path.Combine(temp, "backup"));
            if (!File.Exists(backup)) throw new InvalidOperationException("Backup fixture failed.");
            Console.WriteLine("Self-tests passed."); return 0;
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }
}
