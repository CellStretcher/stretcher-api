namespace Stretcher.Models;

/// <summary>
///     Configuration for the stretcher device. Defines positional limits for
///     the left and right arms along the X axis and limits for the Y axis.
/// </summary>
public class StretcherConfig
{
    /// <summary>
    ///     Maximum X position limit for the left arm.
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 20000, but set to 19750 to provide a safety margin.
    /// </remarks>
    public int LeftArmXMax { get; set; } = 19750;

    /// <summary>
    ///     Minimum X position limit for the left arm.
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 20000, but set to 19750 to provide a safety margin.
    /// </remarks>
    public int LeftArmXMin { get; set; } = 250;

    /// <summary>
    ///     Maximum X position limit for the right arm.
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 20000, but set to 19750 to provide a safety margin.
    /// </remarks>
    public int RightArmXMax { get; set; } = 19750;

    /// <summary>
    ///     Minimum X position limit for the right arm.
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 0, but set to 250 to provide a safety margin.
    /// </remarks>
    public int RightArmXMin { get; set; } = 250;

    /// <summary>
    ///     Upper limit for the Y axis (maximum Y position).
    /// </summary>
    /// <remarks>
    ///     Physical limit might be 1870, but set to 1820 to provide a safety margin.
    /// </remarks>
    public int YMax { get; set; } = 1820;

    /// <summary>
    ///     Lower limit for the Y axis (minimum Y position).
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 0, but set to 50 to provide a safety margin.
    /// </remarks>
    public int YMin { get; set; } = 50;
}