namespace Stretcher.Models;

/// <summary>
///     Represents the position of the arms on all three axes.
/// </summary>
/// <remarks>
///     This struct encapsulates the positions of the left arm, right arm, and Y-axis,
///     providing a convenient way to work with the complete device position state.
/// </remarks>
/// <param name="rightArmX">The position of the right arm.</param>
/// <param name="leftArmX">The position of the left arm.</param>
/// <param name="y">The position of the Y-axis.</param>
public readonly struct MotorPositions(int rightArmX, int leftArmX, int y)
{
	/// <summary>
	///     The position of the right arm in steps.
	/// </summary>
	public int RightArmX { get; } = rightArmX;

	/// <summary>
	///     The position of the left arm in steps.
	/// </summary>
	public int LeftArmX { get; } = leftArmX;

	/// <summary>
	///     The position of the Y-axis in steps.
	/// </summary>
	public int Y { get; } = y;
}
