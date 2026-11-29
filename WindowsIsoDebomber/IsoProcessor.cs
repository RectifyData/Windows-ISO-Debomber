using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.RegularExpressions;

namespace WindowsIsoDebomber;

internal static class IsoProcessor
{
    internal static bool Supports(int build) => build >= 9926 && build < 10240;
    internal static string Hash(string path) { using var s = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(s)); }
    internal static string BootData(string media)
    {
        var bios = Path.Combine(media, @"boot\etfsboot.com");
        var uefi = Path.Combine(media, @"efi\microsoft\boot\efisys.bin");
        if (!File.Exists(bios) || !File.Exists(uefi) || media.Contains('#'))
            throw new InvalidDataException("Original BIOS and UEFI boot images are required.");
        return $"-bootdata:2#p0,e,b{bios}#pEF,e,b{uefi}";
    }

    private static async Task<string> Run(string exe, string cwd, Action<string> log, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = cwd, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        log("> " + Path.GetFileName(exe) + " " + string.Join(" ", args));
        using var proc = Process.Start(psi) ?? throw new IOException("Cannot start process.");
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();
        var output = await stdout; log(output); log(await stderr);
        if (proc.ExitCode != 0) throw new IOException($"{Path.GetFileName(exe)} exit code {proc.ExitCode}. See processing log for details.");
        return output;
    }

    private static ushort Machine(string path)
    {
        using var r = new BinaryReader(File.OpenRead(path));
        if (r.ReadUInt16() != 0x5a4d) throw new InvalidDataException("Invalid kernel DOS header.");
        r.BaseStream.Position = 60; int offset = r.ReadInt32();
        if (offset < 64 || offset > r.BaseStream.Length - 6) throw new InvalidDataException("Invalid PE offset.");
        r.BaseStream.Position = offset;
        if (r.ReadUInt32() != 0x4550) throw new InvalidDataException("Invalid PE header.");
        return r.ReadUInt16();
    }

    private static async Task Patch(string file, string tools, string work, Action<string> log)
    {
        var v = FileVersionInfo.GetVersionInfo(file);
        if (v.FileMajorPart != 10 || v.FileMinorPart != 0 || !Supports(v.FileBuildPart))
            throw new InvalidDataException("Unsupported build: " + v.FileVersion);
        ushort machine = Machine(file);
        string arch = machine switch { 0x14c => "x86", 0x8664 => "x64", _ => throw new NotSupportedException("Unsupported architecture.") };
        string exe = Path.Combine(tools, $"TimeDefuser-Offline-{arch}.exe");
        if (!File.Exists(exe) && arch == "x64") exe = Path.Combine(tools, "TimeDefuser-Offline-amd64.exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("Missing matching official offline TimeDefuser executable.", exe);
        string dir = Path.Combine(work, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        string before = Hash(file);
        await Run(exe, dir, log, file);
        var outputs = Directory.GetFiles(dir, "ntoskrnl-patched-*.exe");
        if (outputs.Length != 1) throw new InvalidDataException("Expected one patch output.");
        var result = outputs[0]; var after = Hash(result);
        var nv = FileVersionInfo.GetVersionInfo(result);
        if (after == before || new FileInfo(result).Length != new FileInfo(file).Length ||
            Machine(result) != machine || nv.FileVersion != v.FileVersion)
            throw new InvalidDataException("Patch output validation failed.");
        File.Copy(result, file, true);
        if (Hash(file) != after) throw new IOException("Kernel hash verification failed.");
        log($"{v.FileVersion} {arch}: {before} -> {after}");
    }

    internal static async Task Process(string source, string dest, string tools, string zip, string adk, Action<string> progress)
    {
        source = Path.GetFullPath(source); dest = Path.GetFullPath(dest); tools = Path.GetFullPath(tools);
        zip = Path.GetFullPath(zip); adk = Path.GetFullPath(adk);
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("Run as administrator for DISM.");
        if (!File.Exists(source) || !source.EndsWith(".iso", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose an existing ISO.");
        if (!dest.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) || File.Exists(dest) ||
            source.Equals(dest, StringComparison.OrdinalIgnoreCase)) throw new IOException("Choose a new output ISO.");
        if (!File.Exists(zip)) throw new FileNotFoundException("7-Zip executable not found.", zip);
        if (!File.Exists(adk)) throw new FileNotFoundException("ADK oscdimg executable not found.", adk);
        if (!Directory.Exists(tools)) throw new DirectoryNotFoundException("TimeDefuser folder not found: " + tools);
        string partial = dest + ".partial.iso", logFile = dest + ".log";
        if (File.Exists(partial)) throw new IOException("An unfinished output ISO exists. Move it aside before retrying.");
        if (File.Exists(logFile)) logFile = dest + "." + Guid.NewGuid().ToString("N") + ".log";
        string work = Path.Combine(Path.GetTempPath(), "wid-" + Guid.NewGuid().ToString("N"));
        string media = Path.Combine(work, "media"), mount = Path.Combine(work, "mount");
        Directory.CreateDirectory(media); Directory.CreateDirectory(mount);
        void Log(string s) { File.AppendAllText(logFile, s + Environment.NewLine); progress(s); }
        string dism = Path.Combine(Environment.SystemDirectory, "dism.exe");
        bool mounted = false;
        try {
            Log("EXPERIMENTAL: bootability and flight-signing compatibility not verified.");
            Log("Original SHA256: " + Hash(source));
            await Run(zip, work, Log, "x", "-y", "-o" + media, source);
            var boot = BootData(media);
            foreach (var name in new[] { "install.wim", "boot.wim" })
            {
                string wim = Path.Combine(media, "sources", name);
                if (!File.Exists(wim)) throw new IOException("WIM media required (ESD/split WIM unsupported): " + name);
                File.SetAttributes(wim, File.GetAttributes(wim) & ~FileAttributes.ReadOnly);
                var info = await Run(dism, work, Log, "/English", "/Get-WimInfo", "/WimFile:" + wim);
                var indexes = Regex.Matches(info, @"(?m)^\s*Index\s*:\s*(\d+)\s*$").Select(m => int.Parse(m.Groups[1].Value)).Distinct().ToArray();
                if (indexes.Length == 0) throw new IOException("No WIM indexes.");
                foreach (int index in indexes) {
                    await Run(dism, work, Log, "/English", "/Mount-Image", "/ImageFile:" + wim, "/Index:" + index, "/MountDir:" + mount);
                    mounted = true;
                    var sys = Path.Combine(mount, @"Windows\System32");
                    await Patch(Path.Combine(sys, "ntoskrnl.exe"), tools, work, Log);
                    var mp = Path.Combine(sys, "ntkrnlmp.exe");
                    if (File.Exists(mp)) await Patch(mp, tools, work, Log);
                    await Run(dism, work, Log, "/English", "/Unmount-Image", "/MountDir:" + mount, "/Commit", "/CheckIntegrity");
                    mounted = false;
                }
            }
            await Run(adk, work, Log, "-m", "-o", "-u2", "-udfver102", "-lWINPREVIEW", boot, media, partial);
            await Run(zip, work, Log, "t", partial);
            Log("Output SHA256: " + Hash(partial)); File.Move(partial, dest);
            Log("Experimental ISO exported. Not verified debombed or bootable.");
        } catch (Exception ex) {
            Log("FAILED: " + ex.ToString());
            if (mounted) {
                try { await Run(dism, work, Log, "/English", "/Unmount-Image", "/MountDir:" + mount, "/Discard"); mounted = false; }
                catch { Log("Mount cleanup failed; retained workspace: " + work); }
            }
            throw;
        } finally {
            if (File.Exists(partial)) File.Delete(partial);
            if (!mounted) { try { Directory.Delete(work, true); } catch (Exception ex) { Log("Cleanup: " + ex.Message); } }
        }
    }
}

internal sealed class IsoProcessForm : Form
{
    private bool busy;
    internal IsoProcessForm()
    {
        Text = "Experimental ISO processing"; Width = 940; Height = 650; MinimumSize = new Size(700, 480);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 3, RowCount = 8 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        TextBox[] fields = Enumerable.Range(0,5).Select(_ => new TextBox { Dock = DockStyle.Fill }).ToArray();
        string[] labels = ["Original ISO", "New output ISO", "TimeDefuser folder", "7z.exe", "oscdimg.exe"];
        for(int i=0; i<5; i++) {
            int n = i; root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(new Label { Text = labels[i], AutoSize = true }, 0, i); root.Controls.Add(fields[i], 1, i);
            var b = new Button { Text = "Browse…", AutoSize = true };
            b.Click += (_,_) => {
                if (n == 2) { using var d = new FolderBrowserDialog(); if(d.ShowDialog(this)==DialogResult.OK) fields[n].Text=d.SelectedPath; }
                else if(n == 1) { using var d = new SaveFileDialog { Filter="ISO|*.iso" }; if(d.ShowDialog(this)==DialogResult.OK) fields[n].Text=d.FileName; }
                else { using var d = new OpenFileDialog { Filter=n==0?"ISO|*.iso":"Executable|*.exe" }; if(d.ShowDialog(this)==DialogResult.OK) { fields[n].Text=d.FileName; if(n==0) fields[1].Text=Path.Combine(Path.GetDirectoryName(d.FileName)!,Path.GetFileNameWithoutExtension(d.FileName)+"-kernel-patched-UNVERIFIED.iso"); } }
            }; root.Controls.Add(b,2,i);
        }
        fields[3].Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"7-Zip\7z.exe");
        fields[4].Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe");
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var warning = new Label { Text="Flight signing is not resolved. Test only in a disposable VM.", AutoSize=true }; root.Controls.Add(warning,0,5); root.SetColumnSpan(warning,3);
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var run = new Button { Text="Process ISO",AutoSize=true }; root.Controls.Add(run,0,6);
        var bar = new ProgressBar { Dock=DockStyle.Fill }; root.Controls.Add(bar,1,6); root.SetColumnSpan(bar,2);
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var log = new TextBox { Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false };
        root.Controls.Add(log,0,7); root.SetColumnSpan(log,3); Controls.Add(root);
        FormClosing += (_,e)=> { if(busy) { e.Cancel=true; MessageBox.Show(this,"Wait for offline servicing to finish."); } };
        run.Click += async (_,_) => {
            busy=true;run.Enabled=false;bar.Style=ProgressBarStyle.Marquee;log.Clear();
            var args=fields.Select(f=>f.Text).ToArray();
            IProgress<string> reporter=new Progress<string>(s=>log.AppendText(s+Environment.NewLine));
            try { await Task.Run(()=>IsoProcessor.Process(args[0],args[1],args[2],args[3],args[4],reporter.Report)); MessageBox.Show(this,"Experimental ISO exported. Boot not verified."); }
            catch(Exception ex) { log.AppendText(ex.Message);MessageBox.Show(this,ex.Message,"Processing failed"); }
            finally { busy=false;run.Enabled=true;bar.Style=ProgressBarStyle.Blocks; }
        };
    }
}
