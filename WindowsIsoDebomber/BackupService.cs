using System.Security.Cryptography;

namespace WindowsIsoDebomber;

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

