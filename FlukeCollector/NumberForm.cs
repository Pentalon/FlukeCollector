using System.ComponentModel;
using FlukeCollector.Resources;

namespace FlukeCollector;

/// <summary>
/// Asks for one number, for softkeys such as SET DELAY and # SAMPLES. Built in code.
/// </summary>
[DesignerCategory("Code")]
internal sealed class NumberForm : Form
{
    private readonly NumericUpDown _number = new() { Width = 110, Anchor = AnchorStyles.Left };

    /// <param name="title">Window title.</param>
    /// <param name="label">Text left of the entry field.</param>
    /// <param name="value">Value shown at the start.</param>
    /// <param name="minimum">Smallest value that can be entered.</param>
    /// <param name="maximum">Largest value that can be entered.</param>
    /// <param name="decimals">Decimal places, 0 for whole numbers.</param>
    /// <param name="increment">Step of the arrow keys. 0: 1 for whole numbers, else 0.1.</param>
    public NumberForm(string title, string label, double value, double minimum, double maximum, int decimals, double increment = 0)
    {
        Text = title;
        AppIcon.ApplyTo(this);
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

        _number.DecimalPlaces = decimals;
        _number.Increment = increment > 0 ? (decimal)increment : decimals == 0 ? 1m : 0.1m;
        _number.Minimum = (decimal)minimum;
        _number.Maximum = (decimal)maximum;
        _number.Value = (decimal)Math.Clamp(value, minimum, maximum);

        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Dock = DockStyle.Fill,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var caption = new Label
        {
            Text = label,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 8, 12, 8),
        };
        grid.Controls.Add(caption, 0, 0);
        grid.Controls.Add(_number, 1, 0);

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

    /// <summary>The entered number.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Number => (double)_number.Value;
}
