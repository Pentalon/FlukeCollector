using System.ComponentModel;
using FlukeCollector.Resources;

namespace FlukeCollector;

/// <summary>Asks for the trigger delay in seconds (softkey SET DELAY). Built in code.</summary>
[DesignerCategory("Code")]
internal sealed class DelayForm : Form
{
    private readonly NumericUpDown _seconds = new()
    {
        DecimalPlaces = 3,
        Increment = 0.1m,
        Minimum = 0,
        Width = 110,
        Anchor = AnchorStyles.Left,
    };

    /// <param name="seconds">Value shown at the start.</param>
    /// <param name="maximum">Longest delay that can be entered, in seconds.</param>
    public DelayForm(double seconds, double maximum)
    {
        Text = UiText.DelayTitle;
        Font = SystemFonts.MessageBoxFont ?? Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        _seconds.Maximum = (decimal)maximum;
        _seconds.Value = (decimal)Math.Clamp(seconds, 0, maximum);

        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Dock = DockStyle.Fill,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var label = new Label
        {
            Text = string.Format(UiText.LabelDelay, maximum),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 8, 12, 8),
        };
        grid.Controls.Add(label, 0, 0);
        grid.Controls.Add(_seconds, 1, 0);

        var ok = new Button { Text = UiText.ButtonOk, AutoSize = true, MinimumSize = new Size(86, 0), DialogResult = DialogResult.OK };
        var cancel = new Button { Text = UiText.ButtonCancel, AutoSize = true, MinimumSize = new Size(86, 0), DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 0),
        };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        grid.Controls.Add(buttons, 0, 1);
        grid.SetColumnSpan(buttons, 2);

        Controls.Add(grid);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    /// <summary>The entered delay in seconds.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Seconds => (double)_seconds.Value;
}
