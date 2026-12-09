using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

internal sealed class Settings
{
    internal const int MinWidth = 160;
    internal const int MinHeight = 75;
    internal const int MaxWidth = 2000;
    internal const int MaxHeight = 800;
    internal Size PopupSize = new Size(420, 120);
    internal bool ClipboardMode;

    internal static Settings Load(string path)
    {
        var settings = new Settings();
        try
        {
            if (!File.Exists(path)) return settings;
            foreach (string line in File.ReadAllLines(path))
            {
                string[] parts = line.Split(new[] { '=' }, 2);
                if (parts.Length != 2) continue;
                if (parts[0] == "mode") settings.ClipboardMode = parts[1] == "clipboard";

                int pixels;
                if (!Int32.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out pixels))
                    continue;
                if (parts[0] == "width" && pixels >= MinWidth && pixels <= MaxWidth)
                    settings.PopupSize.Width = pixels;
                if (parts[0] == "height" && pixels >= MinHeight && pixels <= MaxHeight)
                    settings.PopupSize.Height = pixels;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return settings;
    }

    internal void Save(string path)
    {
        string contents = String.Format(CultureInfo.InvariantCulture, "mode={0}\r\nwidth={1}\r\nheight={2}\r\n",
            ClipboardMode ? "clipboard" : "selection", PopupSize.Width, PopupSize.Height);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, contents);
        if (File.Exists(path)) File.Replace(temporary, path, null);
        else File.Move(temporary, path);
    }
}

internal sealed class SettingsDialog : Form
{
    internal SettingsDialog(Settings settings, Action<Settings> save)
    {
        Text = "QuickBarcode Settings";
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(335, 175);

        var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        mode.Items.AddRange(new[] { "Selected text", "Clipboard changes" });
        mode.SelectedIndex = settings.ClipboardMode ? 1 : 0;
        var width = Dimension(Settings.MinWidth, Settings.MaxWidth, settings.PopupSize.Width);
        var height = Dimension(Settings.MinHeight, Settings.MaxHeight, settings.PopupSize.Height);
        var apply = new Button { Text = "Save", AutoSize = true };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        cancel.Click += delegate { Close(); };
        apply.Click += delegate
        {
            try
            {
                save(new Settings { ClipboardMode = mode.SelectedIndex == 1, PopupSize = new Size((int)width.Value, (int)height.Value) });
                Close();
            }
            catch (IOException ex) { ShowSaveError(ex); }
            catch (UnauthorizedAccessException ex) { ShowSaveError(ex); }
        };
        AcceptButton = apply;
        CancelButton = cancel;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(table, 0, "Trigger", mode);
        AddRow(table, 1, "Width (px)", width);
        AddRow(table, 2, "Height (px)", height);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(apply);
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.Controls.Add(buttons, 0, 3);
        table.SetColumnSpan(buttons, 2);
        Controls.Add(table);
    }

    private static NumericUpDown Dimension(int minimum, int maximum, int value)
    {
        return new NumericUpDown { Minimum = minimum, Maximum = maximum, Value = value, Dock = DockStyle.Fill };
    }

    private static void AddRow(TableLayoutPanel table, int row, string label, Control control)
    {
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
        table.Controls.Add(new Label { Text = label, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, row);
        table.Controls.Add(control, 1, row);
    }

    private void ShowSaveError(Exception error)
    {
        MessageBox.Show(this, "Could not save settings beside QuickBarcode.exe. " + error.Message,
            "QuickBarcode", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
