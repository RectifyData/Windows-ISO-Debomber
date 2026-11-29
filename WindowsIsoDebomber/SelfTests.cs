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
            if (!IsoProcessor.Supports(10074) || IsoProcessor.Supports(10240) || IsoProcessor.Supports(9600)) throw new InvalidOperationException("Build range fixture failed.");
            Directory.CreateDirectory(Path.Combine(temp,"boot")); Directory.CreateDirectory(Path.Combine(temp,"efi","microsoft","boot"));
            File.WriteAllText(Path.Combine(temp,"boot","etfsboot.com"),"fixture"); File.WriteAllText(Path.Combine(temp,"efi","microsoft","boot","efisys.bin"),"fixture");
            if (!IsoProcessor.BootData(temp).StartsWith("-bootdata:2#p0,e,b")) throw new InvalidOperationException("Boot catalog fixture failed.");
            File.Delete(Path.Combine(temp,"boot","etfsboot.com"));
            bool rejected = false; try { IsoProcessor.BootData(temp); } catch (InvalidDataException) { rejected = true; }
            if (!rejected) throw new InvalidOperationException("Missing boot image not rejected.");
            Console.WriteLine("Self-tests passed."); return 0;
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }
}
