using System.Globalization;

namespace FalcoN.Toolkit.Helpers;

public static class ByteSizeFormatter
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB"];

    /// <summary>
    /// Bájt érték emberi olvasásra (1024 alapú egységek).
    /// </summary>
    public static string Format(ulong bytes, int decimals = 1, IFormatProvider? provider = null)
    {
        provider ??= CultureInfo.CurrentCulture;
        if (bytes < 1024)
        {
            return string.Format(provider, "{0} B", bytes);
        }

        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = decimals > 0 ? "0." + new string('#', decimals) : "0";
        return value.ToString(format, provider) + " " + Units[unit];
    }

    public static string Format(long bytes, int decimals = 1, IFormatProvider? provider = null)
        => Format(bytes < 0 ? 0UL : (ulong)bytes, decimals, provider);
}
