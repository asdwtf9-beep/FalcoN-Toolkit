namespace FalcoN.Toolkit.Helpers;

public static class WindowsVersionHelper
{
    /// <summary>
    /// A Windows 11 első buildszáma. A registry ProductName értéke Windows 11-en is "Windows 10"-et mutat,
    /// ezért a buildszám alapján javítjuk.
    /// </summary>
    public const int Windows11FirstBuild = 22000;

    public static string NormalizeProductName(string? productName, int build)
    {
        var name = string.IsNullOrWhiteSpace(productName) ? "Windows" : productName.Trim();
        if (name.StartsWith("Microsoft ", StringComparison.OrdinalIgnoreCase))
        {
            name = name["Microsoft ".Length..];
        }

        if (build >= Windows11FirstBuild && name.Contains("Windows 10", StringComparison.OrdinalIgnoreCase))
        {
            name = name.Replace("Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase);
        }

        return name;
    }

    public static int ParseBuild(string? build)
        => int.TryParse(build?.Split('.')[0], out var value) ? value : 0;
}
