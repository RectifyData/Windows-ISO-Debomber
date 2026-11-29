using System.Text.Json;

namespace WindowsIsoDebomber;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0) { ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); return 0; }
        if (args[0] is "--help" or "-h") { Console.WriteLine("Usage: debomber inspect <mounted-media-dir> [--out report.json]\n       debomber backup <source> <backup-dir>\n       debomber process <source.iso> <output.iso> <timedefuser-dir> <7z.exe> <oscdimg.exe>\n       debomber --self-test"); return 0; }
        if (args[0] == "--self-test") return SelfTests.Run();
        try
        {
            return args[0] switch
            {
                "inspect" when args.Length >= 2 => Inspect(args),
                "backup" when args.Length >= 3 => Backup(args[1], args[2]),
                "process" when args.Length == 6 => ProcessIso(args),
                _ => throw new ArgumentException("Invalid command. Use --help.")
            };
        }
        catch (Exception ex) { Console.Error.WriteLine($"Error: {ex.Message}"); return 2; }
    }

    private static int ProcessIso(string[] args) { IsoProcessor.Process(args[1],args[2],args[3],args[4],args[5],Console.WriteLine).GetAwaiter().GetResult(); return 0; }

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

