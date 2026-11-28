using System.Text.Json;

namespace WindowsIsoDebomber;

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

