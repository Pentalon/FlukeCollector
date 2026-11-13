namespace FlukeCollector.Menus;

/// <summary>Label above one of the keys F1..F5.</summary>
/// <param name="Text">One or two lines, separated by a line feed. Empty for a key without function.</param>
/// <param name="Selected">Drawn inverse: this is the active setting.</param>
/// <param name="Enabled">False draws the label dim: the key does nothing.</param>
/// <param name="Tip">Explanation shown as a tooltip over the label and its key, e.g. why the key does nothing. Empty for none.</param>
internal readonly record struct SoftkeyLabel(string Text, bool Selected = false, bool Enabled = true, string Tip = "")
{
    public static readonly SoftkeyLabel None = new(string.Empty, false, false);
}
