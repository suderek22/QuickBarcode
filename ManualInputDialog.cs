using System.Drawing;
using System.Windows.Forms;

internal sealed class ManualInputDialog : Form
{
    private readonly TextBox input;
    internal string Value { get { return input.Text; } }

    internal ManualInputDialog()
    {
        Text = "QuickBarcode Manual input";
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(380, 165);

        var label = new Label { Text = "&Text to encode", AutoSize = true };
        input = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
        var generate = new Button { Text = "Generate", AutoSize = true, Enabled = false };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        input.TextChanged += delegate { generate.Enabled = input.TextLength > 0; };
        generate.Click += delegate { DialogResult = DialogResult.OK; Close(); };
        cancel.Click += delegate { Close(); };
        AcceptButton = generate;
        CancelButton = cancel;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(generate);
        layout.Controls.Add(label, 0, 0);
        layout.Controls.Add(input, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        Controls.Add(layout);
        ActiveControl = input;
    }
}
