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
    public int LeftArmXMax { get; set; }

    /// <summary>
    ///     Minimum X position limit for the left arm.
    /// </summary>
    public int LeftArmXMin { get; set; }

    /// <summary>
    ///     Maximum X position limit for the right arm.
    /// </summary>
    public int RightArmXMax { get; set; }

    /// <summary>
    ///     Minimum X position limit for the right arm.
    /// </summary>
    public int RightArmXMin { get; set; }

    /// <summary>
    ///     Upper limit for the Y axis (maximum Y position).
    /// </summary>
    public int YMax { get; set; }

    /// <summary>
    ///     Lower limit for the Y axis (minimum Y position).
    /// </summary>
    public int YMin { get; set; }
}