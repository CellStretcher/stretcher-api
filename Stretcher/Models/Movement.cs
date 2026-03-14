namespace Stretcher.Models;

/// <summary>
///     Represents a requested movement for the device.
/// </summary>
/// <param name="rightX">The number of movement steps for the right arm.</param>
/// <param name="leftX">The number of movement steps for the left arm.</param>
/// <param name="y">The movement steps for the Y-axis.</param>
/// <param name="time">The duration of the movement in milliseconds.</param>
/// <param name="isLinearMode">Indicates whether the movement uses linear (true) or sinusoidal (false) motion.</param>
public struct Movement(
    int rightX,
    int leftX,
    int y,
    int time,
    bool isLinearMode = true)
{
	/// <summary>
	///     The number of movement steps for the right arm.
	/// </summary>
	public int RightX { get; set; } = rightX;

	/// <summary>
	///     The number of movement steps for the left arm.
	/// </summary>
	public int LeftX { get; set; } = leftX;

	/// <summary>
	///     The movement steps for the Y-axis.
	/// </summary>
	public int Y { get; set; } = y;

	/// <summary>
	///     The duration of the movement in milliseconds.
	///     Must be a non-negative value; validation methods will report errors for invalid values.
	/// </summary>
	public int Time { get; set; } = time;

	/// <summary>
	///     Indicates whether the movement uses linear (<c>true</c>) or sinusoidal (<c>false</c>) motion.
	/// </summary>
	public bool IsLinearMode { get; set; } = isLinearMode;
}