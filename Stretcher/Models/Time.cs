namespace Stretcher.Models;

/// <summary>
///     Represents a movement duration that can be specified either as absolute milliseconds or as a percentage.
/// </summary>
public struct Time
{
    private readonly int? _milliseconds;
    private readonly float? _speedPercent;

    private Time(int? milliseconds, float? speedPercent)
    {
        if (!milliseconds.HasValue && !speedPercent.HasValue)
            throw new ArgumentException("Either milliseconds or percent must be provided.");
        
        _milliseconds = milliseconds;
        _speedPercent = speedPercent;
    }

    /// <summary>
    ///     Creates a movement time from absolute milliseconds.
    /// </summary>
    /// <param name="milliseconds">The duration in milliseconds.</param>
    /// <returns>A new MovementTime instance initialized with absolute milliseconds.</returns>
    public static Time FromMilliseconds(int milliseconds)
    {
        return new Time(Math.Clamp(milliseconds, 0, int.MaxValue), null);
    }

    /// <summary>
    ///     Creates a time from movement speed in percentage.
    /// </summary>
    /// <param name="percentage">The percentage of the maximum speed (0-100).</param>
    /// <returns>A new MovementTime instance initialized with a percentage.</returns>
    public static Time FromSpeedPercentage(float percentage)
    {
        return new Time(null, Math.Clamp(percentage, 0f, 100f));
    }

    /// <summary>
    ///     Resolves the time to absolute milliseconds based on the available time window.
    /// </summary>
    /// <param name="minMilliseconds">The minimum allowed milliseconds for this movement.</param>
    /// <param name="maxMilliseconds">The maximum allowed milliseconds for this movement.</param>
    /// <param name="config">The config used for Resolution.</param>
    /// <returns>The resolved duration in milliseconds.</returns>
    public int Resolve(int minMilliseconds, int maxMilliseconds, StretcherConfig config)
    {
        if (_milliseconds.HasValue)
            return _milliseconds.Value;
        
        if (_speedPercent.HasValue)
        {
            var fraction = _speedPercent.Value / 100d;
            if (config.LinearTimeFromSpeedPercentage)
            {
                var range = maxMilliseconds - minMilliseconds;

                if (range <= 0)
                    return maxMilliseconds;
            
                return (int)Math.Round(minMilliseconds + Math.Clamp(1 - fraction, 0, 1) * range);
            }

            var time = (int)Math.Round(minMilliseconds * (1 / (fraction + 1e-8f)));
            return Math.Clamp(time, Math.Min(minMilliseconds, maxMilliseconds), maxMilliseconds);
        }
        
        return 0;
    }
}

