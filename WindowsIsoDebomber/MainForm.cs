using System.Text.Json;

namespace WindowsIsoDebomber;

public sealed class MainForm : Form
{
    private readonly TextBox path = new() { Dock = DockStyle.Fill, PlaceholderText = "Choose a mounted or extracted Windows ISO folder" };
    private readonly TextBox report = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9) };
    private readonly Button inspect = new() { Text = "Inspect media", AutoSize = true };
    private readonly Button save = new() { Text = "Save report", AutoSize = true, Enabled = false };
    private readonly Button backup = new() { Text = "Back up a file", AutoSize = true };
    private readonly Label status = new() { Dock = DockStyle.Bottom, Height = 28, Text = "Select a mounted or extracted ISO folder to begin." };
    private string? reportJson;

    public MainForm()
    {
        Text = "Windows ISO Debomber"; Width = 1000; Height = 700; MinimumSize = new Size(700, 480);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(new Label { Text = "Windows installation media", AutoSize = true, Font = new Font(Font, FontStyle.Bold) }, 0, 0);
        var selection = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
        selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); selection.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var browse = new Button { Text = "Browse…", AutoSize = true };
        browse.Click += (_, _) => { using var dialog = new FolderBrowserDialog { Description = "Select the mounted or extracted Windows ISO folder" }; if (dialog.ShowDialog(this) == DialogResult.OK) path.Text = dialog.SelectedPath; };
        selection.Controls.Add(path, 0, 0); selection.Controls.Add(browse, 1, 0); root.Controls.Add(selection, 0, 1);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var process = new Button { Text = "Process ISO…", AutoSize = true }; process.Click += (_, _) => { using var dialog = new IsoProcessForm(); dialog.ShowDialog(this); }; actions.Controls.AddRange([inspect, save, backup, process]); root.Controls.Add(actions, 0, 2);
        root.Controls.Add(report, 0, 3); Controls.Add(root); Controls.Add(status);
        inspect.Click += async (_, _) => await InspectAsync();
        save.Click += (_, _) => SaveReport();
        backup.Click += async (_, _) => await BackupAsync();
    }

    private void SetBusy(bool busy) { inspect.Enabled = !busy; backup.Enabled = !busy; save.Enabled = !busy && reportJson != null; UseWaitCursor = busy; }

    private async Task InspectAsync()
    {
        var selectedPath = path.Text;
        reportJson = null; report.Clear(); SetBusy(true); status.Text = "Inspecting media. Large image files may take some time…";
        try
        {
            var result = await Task.Run(() => Inspector.Inspect(selectedPath));
            reportJson = JsonSerializer.Serialize(result, Program.JsonOptions);
            report.Text = reportJson; status.Text = result.IsWindowsMedia ? "Inspection complete." : "Windows installation media was not detected.";
        }
        catch (Exception ex) { status.Text = "Inspection failed."; MessageBox.Show(this, ex.Message, "Inspection failed", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { SetBusy(false); }
    }

    private void SaveReport()
    {
        if (reportJson == null) return;
        using var dialog = new SaveFileDialog { Filter = "JSON report (*.json)|*.json", FileName = "inspection.json", OverwritePrompt = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { File.WriteAllText(dialog.FileName, reportJson); status.Text = "Report saved."; }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not save report", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task BackupAsync()
    {
        using var file = new OpenFileDialog { Title = "Select a file to back up" };
        if (file.ShowDialog(this) != DialogResult.OK) return;
        using var folder = new FolderBrowserDialog { Description = "Select the backup destination" };
        if (folder.ShowDialog(this) != DialogResult.OK) return;
        SetBusy(true); status.Text = "Creating and verifying backup…";
        try
        {
            var target = await Task.Run(() => BackupService.CopyWithHash(file.FileName, folder.SelectedPath));
            status.Text = "Backup verified."; MessageBox.Show(this, $"Backup created:\n{target}", "Backup complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { status.Text = "Backup failed."; MessageBox.Show(this, ex.Message, "Backup failed", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { SetBusy(false); }
    }
}
