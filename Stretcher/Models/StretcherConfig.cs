using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;

namespace Stretcher.Models;

/// <summary>
///     Configuration for the stretcher device. Defines positional limits for
///     the left and right arms along the X axis and limits for the Y axis.
/// </summary>
public record StretcherConfig
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="StretcherConfig"/> class.
    /// </summary>
    /// <remarks>
    ///     This constructor calculates the number of steps per micrometer based on the configured micrometers per step.
    /// </remarks>
    public StretcherConfig()
    {
        StepsPerMicrometer = 1 / MicrometersPerStep;
    }

    /// <summary>
    ///     Maximum X position limit for the left arm.
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 20000, but set to 19750 to provide a safety margin.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int LeftArmXMax { get; set; } = 19750;

    /// <summary>
    ///     Minimum X position limit for the left arm.
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 20000, but set to 19750 to provide a safety margin.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int LeftArmXMin { get; set; } = 250;

    /// <summary>
    ///     Maximum X position limit for the right arm.
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 20000, but set to 19750 to provide a safety margin.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int RightArmXMax { get; set; } = 19750;

    /// <summary>
    ///     Minimum X position limit for the right arm.
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 0, but set to 250 to provide a safety margin.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int RightArmXMin { get; set; } = 250;

    /// <summary>
    ///     Upper limit for the Y axis (maximum Y position).
    /// </summary>
    /// <remarks>
    ///     Physical limit might be 1870, but set to 1820 to provide a safety margin.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int YMax { get; set; } = 1720;

    /// <summary>
    ///     Lower limit for the Y axis (minimum Y position).
    /// </summary>
    /// <remarks>
    ///     Physical limit should be 0, but set to 50 to provide a safety margin.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int YMin { get; set; } = 150;
    
    /// <summary>
    ///    Minimum sum of both arms positions in steps.
    ///    This value prevents the two arm mounts from colliding on the rail.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int MinDistanceBetweenArmMounts { get; set; } = 1500;

    /// <summary>
    ///     Number of micrometers per step for the stretcher device.
    /// </summary>
    /// <remarks>
    ///     This value is based on manual testing and measurement.
    /// </remarks>
    [Range(0.0, double.MaxValue)]
    public float MicrometersPerStep { get; set; } = 3.15942f;

    /// <summary>
    ///     Number of steps per micrometer for the stretcher device.
    /// </summary>
    /// <remarks>
    ///     This value is derived from the inverse of <see cref="MicrometersPerStep" />.
    /// </remarks>
    [JsonIgnore]
    public float StepsPerMicrometer { get; set; }

    /// <summary>
    ///     The gap between the range of the two arms in micrometers. This is the (theoretical) distance between the centers of
    ///     the two arms when they are at position 0.
    ///     This value is needed alongside the arms positions to calculate the actual distance between the arms.
    /// </summary>
    /// <remarks>
    ///     This value is based on manual measurement and the usage of <see cref="MicrometersPerStep" />.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public float GapBetweenArmsRange { get; set; } = 14907.3f;

    /// <summary>
    ///     Threshold value for the gap between the arms in micrometers.
    /// </summary>
    /// <remarks>
    ///     This value is used to determine the acceptable range for the gap between the arms.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public float GapThreshold { get; set; } = 5000f;

    /// <summary>
    ///     The Size of the left membrane bracket in micrometers measured from the center of the arm to the edge of the
    ///     bracket.
    /// </summary>
    /// <remarks>
    ///     This value is based on manual measurement.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public float LeftMembraneBracketSize { get; set; } = 13000f;

    /// <summary>
    ///     The Size of the right membrane bracket in micrometers measured from the center of the arm to the edge of the
    ///     bracket.
    /// </summary>
    /// <remarks>
    ///     This value is based on manual measurement.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public float RightMembraneBracketSize { get; set; } = 14000f;

    /// <summary>
    ///     Indicates whether asymmetric completion is allowed during the operation of the stretcher device.
    ///     This means that the movements of the left and right arms can complete at different times,
    ///     rather than requiring both arms to complete their movements simultaneously. If using balanced movements,
    ///     asymmetric completion can result in losing the focus position during movement, however, the focus position
    ///     is regained after both arms movements are completed.
    /// </summary>
    /// <remarks>
    ///     When set to true, the stretcher device permits asymmetric completion of movements.
    ///     If the value is false, symmetric completion is enforced and movements that require
    ///     asymmetric completion are blocked.
    /// </remarks>
    public bool AllowAsymmetricCompletion { get; set; } = true;

    /// <summary>
    ///     Indicates whether invalid movements should be automatically corrected by the system.
    /// </summary>
    /// <remarks>
    ///     When set to true, the system will attempt to adjust invalid movements that are outside the valid range
    ///     to ensure they comply with the defined limits. Default value is false.
    /// </remarks>
    public bool AutoCorrectInvalidMovements { get; set; } = true;
    
    /// <summary>
    ///     Indicates the type of time calculation from the speed percentage.
    /// </summary>
    /// <remarks>
    ///     When set to true the percentage value is applied to the time range between the minimum and
    ///     maximum time for the movement. When set to false, the time is calculated
    ///     as the percentage of the minimal time (maximum speed) of the movement. Default value is false.
    /// </remarks>
    public bool LinearTimeFromSpeedPercentage { get; set; }

    /// <summary>
    ///     The critical value that causes an overflow in the firmware.
    /// </summary>
    /// <remarks>
    ///     This is a firmware limitation (2^16) and is used to validate time parameters and time base calculations.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int FirmwareOverflowValue { get; set; } = 65536;

    /// <summary>
    ///     The minimum time per movement step used in firmware timing calculations.
    /// </summary>
    /// <remarks>
    ///     This constant is derived from the firmware implementation and is used to compute
    ///     minimum movement times and speed-related timing constraints.
    ///     Corresponds to the "Tst" value in the firmware.
    /// </remarks>
    [Range(0.0, double.MaxValue)]
    public float FirmwareMinStepTime { get; set; } = 0.493f;

    /// <summary>
    ///     The time base constant from the firmware motion profile calculation.
    /// </summary>
    /// <remarks>
    ///     This value is part of the firmware's time shift calculation formula.
    ///     It represents the smallest time unit used.
    ///     Derived from firmware implementation.
    ///     Corresponds to the "Tbase" value in the firmware.
    /// </remarks>
    [Range(0.0, double.MaxValue)]
    public float FirmwareTimeBase { get; set; } = 0.0016f;

    /// <summary>
    ///     The linear motion mode offset value from the firmware.
    /// </summary>
    /// <remarks>
    ///     This is the base time value for linear motion profile calculations in the firmware.
    ///     In the firmware this value forms together with the time shift the time base for the timer between steps.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int FirmwareLinearModeSpeedOffset { get; set; } = 290;

    /// <summary>
    ///     The sinusoidal motion mode maximum speed offset value from the firmware.
    /// </summary>
    /// <remarks>
    ///     This is the maximum base time value for sinusoidal motion profile calculations in the firmware.
    ///     In the firmware this value is the maximum of values that form together with the
    ///     time shift the time base for the timer between steps.
    /// </remarks>
    [Range(0, int.MaxValue)]
    public int FirmwareSinusoidalModeSpeedOffset { get; set; } = 400;
    
    /// <summary>
    ///     The percentage of the maximum speed for movements along the Y axis. This setting is used to reduce
    ///     unexpected errors during y-axis movements, which occur more often for faster movements.
    /// </summary>
    [Range(0.01, 100)]
    public float YAxisMaxSpeedPercentage { get; set; } = 100f;
}