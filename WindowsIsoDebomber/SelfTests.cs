namespace WindowsIsoDebomber;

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
