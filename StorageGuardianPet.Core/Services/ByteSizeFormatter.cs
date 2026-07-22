namespace StorageGuardianPet.Core.Services;

public static class ByteSizeFormatter
{
    public static string Format(long bytes)
    {
        var safeBytes = Math.Max(0, bytes);
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        var value = (double)safeBytes;
        var unitIndex = 0;

        while (value >= 1024d && unitIndex < units.Length - 1)
        {
            value /= 1024d;
            unitIndex++;
        }

        var format = unitIndex switch
        {
            0 => "0",
            1 or 2 => value >= 100 ? "0" : value >= 10 ? "0.0" : "0.00",
            _ => value >= 100 ? "0.0" : "0.00"
        };

        return $"{value.ToString(format, System.Globalization.CultureInfo.InvariantCulture)} {units[unitIndex]}";
    }
}
