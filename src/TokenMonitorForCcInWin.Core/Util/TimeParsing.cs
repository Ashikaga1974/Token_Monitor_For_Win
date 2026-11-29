using System.Globalization;

namespace TokenMonitorForCcInWin.Core.Util;

/// <summary>
/// Helpers for robust parsing of timestamps.
/// Port of parse_iso_datetime from backend/cli.py.
/// </summary>
public static class TimeParsing
{
    /// <summary>
    /// Parses an ISO 8601 string or a numeric Unix timestamp into a UTC point in time.
    /// If there is no time zone, UTC is assumed. Returns null for invalid input.
    /// </summary>
    public static DateTimeOffset? ParseFlexible(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // Numeric Unix timestamp (seconds)
        if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double unixSeconds))
        {
            try
            {
                return DateTimeOffset.FromUnixTimeMilliseconds((long)(unixSeconds * 1000.0));
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }

        if (DateTimeOffset.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset parsed))
        {
            return parsed;
        }

        return null;
    }
}
