using System.Runtime.InteropServices;
using FlukeCollector.Controls;

namespace FlukeCollector;

public partial class MainForm : Form
{
    // Client area width : height. All sizes inside derive from the window size.
    private const float AspectRatio = 2.6f;
    private const int BaseClientWidth = 1040;
    private const int MinClientWidth = 650;

    private readonly DisplayPanel _display = new();
    private readonly TerminalPanel _terminals = new();
    private readonly Dictionary<string, PanelButton> _functionKeys = new();
    private readonly PanelButton[] _softkeys = new PanelButton[5];
    private PanelButton _powerKey = null!;

    public MainForm()
    {
        InitializeComponent();
        BuildFrontPanel();

        // AutoScaleMode is None: the panel scales itself with the window.
        // Only the start size has to follow the monitor scaling.
        float dpiScale = DeviceDpi / 96f;
        ClientSize = ClientSizeForWidth((int)(BaseClientWidth * dpiScale));
        MinimumSize = SizeFromClientSize(ClientSizeForWidth((int)(MinClientWidth * dpiScale)));
        MaximizeBox = false; // a maximized window cannot keep the aspect ratio

        ShowPlaceholder();
    }

    private static Size ClientSizeForWidth(int width) => new(width, (int)Math.Round(width / AspectRatio));

    // ---------------------------------------------------------------------
    // Layout
    // ---------------------------------------------------------------------

    private void BuildFrontPanel()
    {
        BackColor = PanelTheme.Body;

        // Root: terminals left, everything else right.
        var root = new BufferedTable { BackColor = PanelTheme.Body, Padding = new Padding(6) };
        root.SetColumns(23f, 77f);
        root.SetRows(100f);
        root.Controls.Add(_terminals, 0, 0);

        // Right side: display, softkey row, key block.
        var right = new BufferedTable { BackColor = PanelTheme.Body };
        right.SetColumns(100f);
        right.SetRows(52f, 12f, 36f);
        root.Controls.Add(right, 1, 0);

        _display.HeaderTitle = "FlukeCollector";
        _display.HeaderSubtitle = "LAN data collector for the 8846A";
        right.Controls.Add(_display, 0, 0);
        right.Controls.Add(BuildSoftkeyRow(), 0, 1);
        right.Controls.Add(BuildKeyBlock(), 0, 2);

        Controls.Add(root);
    }

    /// <summary>BACK, F1..F5, MEMORY. Same column grid as the softkey labels in the display.</summary>
    private BufferedTable BuildSoftkeyRow()
    {
        var row = new BufferedTable { BackColor = PanelTheme.Body };
        row.SetEqualColumns(DisplayPanel.KeyColumns);
        row.SetRows(100f);

        row.Controls.Add(CreateKey("BACK", KeyStyle.Soft, OnBackClicked), 0, 0);
        for (int i = 0; i < _softkeys.Length; i++)
        {
            int index = i;
            _softkeys[i] = CreateKey($"F{i + 1}", KeyStyle.Soft, (_, _) => OnSoftkeyClicked(index));
            row.Controls.Add(_softkeys[i], i + 1, 0);
        }

        row.Controls.Add(CreateKey("MEMORY", KeyStyle.Light, OnMemoryClicked), 6, 0);
        return row;
    }

    /// <summary>
    /// Key block in the arrangement of the meter:
    /// column 0 = RANGE up / RANGE / RANGE down, columns 1..7 = two rows of keys,
    /// column 8 = power key (connect / disconnect).
    /// </summary>
    private BufferedTable BuildKeyBlock()
    {
        var block = new BufferedTable { BackColor = PanelTheme.Body };
        block.SetEqualColumns(9);
        block.SetEqualRows(6); // range keys span 2 rows, all other keys 3 rows

        // Range column
        AddKey(block, CreateKey("▲", KeyStyle.Dark, OnRangeUpClicked), 0, 0, 2);
        AddKey(block, CreateKey("RANGE", KeyStyle.Dark, OnRangeAutoClicked), 0, 2, 2);
        AddKey(block, CreateKey("▼", KeyStyle.Dark, OnRangeDownClicked), 0, 4, 2);

        // Upper row
        AddFunctionKey(block, "DCV", 1, 0);
        AddFunctionKey(block, "ACV", 2, 0);
        AddFunctionKey(block, "DCI", 3, 0);
        AddFunctionKey(block, "ACI", 4, 0);
        AddFunctionKey(block, "Ω", 5, 0);
        AddKey(block, CreateKey("TRIG", KeyStyle.Light, OnTrigClicked), 6, 0, 3);
        AddKey(block, CreateKey("INSTR\nSETUP", KeyStyle.Light, OnInstrSetupClicked), 7, 0, 3);

        // Lower row
        AddFunctionKey(block, "CONT\nDIODE", 1, 3);
        AddFunctionKey(block, "FREQ\nPERIOD", 2, 3);
        AddFunctionKey(block, "CAP", 3, 3);
        AddFunctionKey(block, "TEMP", 4, 3);
        AddKey(block, CreateKey("ZERO", KeyStyle.Dark, OnZeroClicked), 5, 3, 3);
        AddKey(block, CreateKey("ANALYZE", KeyStyle.Accent, OnAnalyzeClicked), 6, 3, 3);
        AddKey(block, CreateKey("MEAS\nSETUP", KeyStyle.Light, OnMeasSetupClicked), 7, 3, 3);

        // Power key = connect / disconnect
        _powerKey = CreateKey("I/O", KeyStyle.Power, OnPowerClicked);
        AddKey(block, _powerKey, 8, 3, 3);

        return block;
    }

    private static PanelButton CreateKey(string text, KeyStyle style, EventHandler onClick)
    {
        var key = new PanelButton(text, style);
        key.Click += onClick;
        return key;
    }

    private static void AddKey(TableLayoutPanel block, PanelButton key, int column, int row, int rowSpan)
    {
        block.Controls.Add(key, column, row);
        block.SetRowSpan(key, rowSpan);
    }

    private void AddFunctionKey(TableLayoutPanel block, string text, int column, int row)
    {
        PanelButton key = CreateKey(text, KeyStyle.Dark, (_, _) => OnFunctionClicked(text));
        _functionKeys[text] = key;
        AddKey(block, key, column, row, 3);
    }

    // ---------------------------------------------------------------------
    // Key handlers. No device communication yet: they only show that the
    // key was recognized. The real functions follow step by step.
    // ---------------------------------------------------------------------

    private void ShowPlaceholder()
    {
        _display.ValueText = "-.------";
        _display.UnitText = string.Empty;
        _display.StatusText = "NOT CONNECTED";
        _display.RangeText = string.Empty;
        _display.SetSoftkeys();
        _terminals.Selection = TerminalSelection.Unknown;
    }

    private void OnFunctionClicked(string function)
    {
        foreach (KeyValuePair<string, PanelButton> pair in _functionKeys)
        {
            pair.Value.Lit = pair.Key == function;
        }

        _display.RangeText = function.Replace('\n', '/');
    }

    private void OnSoftkeyClicked(int index) => _display.StatusText = $"F{index + 1}";

    private void OnBackClicked(object? sender, EventArgs e) => _display.StatusText = "BACK";

    private void OnMemoryClicked(object? sender, EventArgs e) => _display.StatusText = "MEMORY";

    private void OnRangeUpClicked(object? sender, EventArgs e) => _display.StatusText = "RANGE UP";

    private void OnRangeAutoClicked(object? sender, EventArgs e) => _display.StatusText = "RANGE";

    private void OnRangeDownClicked(object? sender, EventArgs e) => _display.StatusText = "RANGE DOWN";

    private void OnTrigClicked(object? sender, EventArgs e) => _display.StatusText = "TRIG";

    private void OnZeroClicked(object? sender, EventArgs e) => _display.StatusText = "ZERO";

    private void OnAnalyzeClicked(object? sender, EventArgs e) => _display.StatusText = "ANALYZE";

    private void OnInstrSetupClicked(object? sender, EventArgs e) => _display.StatusText = "INSTR SETUP";

    private void OnMeasSetupClicked(object? sender, EventArgs e) => _display.StatusText = "MEAS SETUP";

    private void OnPowerClicked(object? sender, EventArgs e) => _display.StatusText = "POWER";

    // ---------------------------------------------------------------------
    // Fixed aspect ratio while resizing
    // ---------------------------------------------------------------------

    private const int WM_SIZING = 0x0214;
    private const int WMSZ_LEFT = 1;
    private const int WMSZ_RIGHT = 2;
    private const int WMSZ_TOP = 3;
    private const int WMSZ_TOPLEFT = 4;
    private const int WMSZ_TOPRIGHT = 5;
    private const int WMSZ_BOTTOM = 6;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_SIZING)
        {
            KeepAspectRatio(ref m);
        }

        base.WndProc(ref m);
    }

    private void KeepAspectRatio(ref Message m)
    {
        RECT rc = Marshal.PtrToStructure<RECT>(m.LParam);

        // The ratio applies to the client area, so take out title bar and borders.
        int frameWidth = Width - ClientSize.Width;
        int frameHeight = Height - ClientSize.Height;
        int edge = (int)m.WParam;

        if (edge is WMSZ_TOP or WMSZ_BOTTOM)
        {
            // Height was dragged: adjust the width.
            int clientHeight = rc.Bottom - rc.Top - frameHeight;
            rc.Right = rc.Left + (int)Math.Round(clientHeight * AspectRatio) + frameWidth;
        }
        else
        {
            // Width or a corner was dragged: adjust the height.
            int clientWidth = rc.Right - rc.Left - frameWidth;
            int height = (int)Math.Round(clientWidth / AspectRatio) + frameHeight;
            if (edge is WMSZ_TOPLEFT or WMSZ_TOPRIGHT)
            {
                rc.Top = rc.Bottom - height;
            }
            else
            {
                rc.Bottom = rc.Top + height;
            }
        }

        Marshal.StructureToPtr(rc, m.LParam, false);
        m.Result = 1;
    }
}
