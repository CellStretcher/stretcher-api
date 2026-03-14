namespace Stretcher.Models;

/// <summary>
///     Specifies the control mode for the device's movement.
/// </summary>
public enum ControlMode
{
    /// <summary>
    ///     Controls the left arm of the device.
    /// </summary>
    LeftArm,

    /// <summary>
    ///     Controls the right arm of the device.
    /// </summary>
    RightArm,

    /// <summary>
    ///     Controls both arms of the device simultaneously.
    /// </summary>
    BothArms
}