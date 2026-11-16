using System.ComponentModel;
using FlukeCollector.Resources;

namespace FlukeCollector;

/// <summary>
/// Help of the Analyze window: a long text to scroll and to copy from.
/// Not modal, so it can stay open beside the plot. Built in code.
/// </summary>
[DesignerCategory("Code")]
internal sealed class PlotHelpForm : Form
{
    public PlotHelpForm(string title, string text)
    {
        Text = title;
        AppIcon.ApplyTo(this);
        Font = SystemFonts.MessageBoxFont ?? Font;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(680, 600);
        MinimumSize = new Size(360, 240);
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;

        var body = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            WordWrap = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = SystemColors.Window, // a read-only field would be grey
            ForeColor = SystemColors.WindowText,
            Dock = DockStyle.Fill,
            TabStop = false,

            // The text field breaks a line only at CR LF.
            Text = text.ReplaceLineEndings("\r\n"),
        };

        // Without this the whole text is selected when the field gets the focus.
        body.Select(0, 0);

        // Some room between the text and the frame of the window.
        var frame = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 12, 0, 12), BackColor = SystemColors.Window };
        frame.Controls.Add(body);

        var close = new Button { Text = UiText.ButtonClose, AutoSize = true, MinimumSize = new Size(86, 0) };
        close.Click += (_, _) => Close();
        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Bottom,
            Padding = new Padding(8),
        };
        buttons.Controls.Add(close);

        // The fill control first, then the edge.
        Controls.Add(frame);
        Controls.Add(buttons);
        AcceptButton = close;
        CancelButton = close; // Esc closes the window
        ActiveControl = close;
    }
}
