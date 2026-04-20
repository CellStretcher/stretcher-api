namespace Stretcher.Models;

/// <summary>
///     Represents the position of the arms on all three axes.
/// </summary>
/// <remarks>
///     This struct encapsulates the positions of the left arm, right arm, and Y-axis,
///     providing a convenient way to work with the complete device position state.
/// </remarks>
/// <param name="RightArmX">The position of the right arm.</param>
/// <param name="LeftArmX">The position of the left arm.</param>
/// <param name="Y">The position of the Y-axis.</param>
public record MotorPositions(int RightArmX, int LeftArmX, int Y)
{
	/// <summary>
	///     The position of the right arm in steps.
	/// </summary>
	public int RightArmX { get; } = RightArmX;

	/// <summary>
	///     The position of the left arm in steps.
	/// </summary>
	public int LeftArmX { get; } = LeftArmX;

	/// <summary>
	///     The position of the Y-axis in steps.
	/// </summary>
	public int Y { get; } = Y;
}
