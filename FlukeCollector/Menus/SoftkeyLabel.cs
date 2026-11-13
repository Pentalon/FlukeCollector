namespace FlukeCollector.Menus;

/// <summary>Label above one of the keys F1..F5.</summary>
/// <param name="Text">One or two lines, separated by a line feed. Empty for a key without function.</param>
/// <param name="Selected">Drawn inverse: this is the active setting.</param>
/// <param name="Enabled">False draws the label dim: the key does nothing.</param>
internal readonly record struct SoftkeyLabel(string Text, bool Selected = false, bool Enabled = true)
{
    public static readonly SoftkeyLabel None = new(string.Empty, false, false);
}
