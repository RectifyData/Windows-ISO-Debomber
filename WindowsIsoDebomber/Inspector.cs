using System.Security.Cryptography;

namespace WindowsIsoDebomber;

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

