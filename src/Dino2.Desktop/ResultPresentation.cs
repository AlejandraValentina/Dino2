using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Dino2.Desktop;

internal static class ResultPresentation
{
    internal static void SetColumns(DataGrid grid, params (string Path, string Header, string? Format)[] fields)
    {
        grid.AutoGenerateColumns = false;
        foreach (var (path, header, format) in fields)
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding(path) { StringFormat = format, TargetNullValue = "—" }
            });
        grid.FrozenColumnCount = 1;
        DisplayPreferences.AttachPowerGrid(grid);
        grid.Language = System.Windows.Markup.XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag);
    }

    internal static string? Percent(double reference, double delta) =>
        reference == 0 ? null : (delta / Math.Abs(reference)).ToString("+0.##%;−0.##%;0%", CultureInfo.CurrentCulture);
}
