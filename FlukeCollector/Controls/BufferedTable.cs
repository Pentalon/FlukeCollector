namespace FlukeCollector.Controls;

/// <summary>TableLayoutPanel without flicker while the window is resized.</summary>
internal sealed class BufferedTable : TableLayoutPanel
{
    public BufferedTable()
    {
        DoubleBuffered = true;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
    }

    /// <summary>Creates equally wide columns.</summary>
    public void SetEqualColumns(int count)
    {
        ColumnCount = count;
        ColumnStyles.Clear();
        for (int i = 0; i < count; i++)
        {
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / count));
        }
    }

    /// <summary>Creates equally high rows.</summary>
    public void SetEqualRows(int count)
    {
        RowCount = count;
        RowStyles.Clear();
        for (int i = 0; i < count; i++)
        {
            RowStyles.Add(new RowStyle(SizeType.Percent, 100f / count));
        }
    }

    /// <summary>Creates columns with the given percent widths.</summary>
    public void SetColumns(params float[] percents)
    {
        ColumnCount = percents.Length;
        ColumnStyles.Clear();
        foreach (float p in percents)
        {
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, p));
        }
    }

    /// <summary>Creates rows with the given percent heights.</summary>
    public void SetRows(params float[] percents)
    {
        RowCount = percents.Length;
        RowStyles.Clear();
        foreach (float p in percents)
        {
            RowStyles.Add(new RowStyle(SizeType.Percent, p));
        }
    }
}
