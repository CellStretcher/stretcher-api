namespace Stretcher.Models;

/// <summary>
///     Specifies the movement component that caused a validation error.
/// </summary>
public enum MovementComponent
{
	/// <summary>
	///     The position update for the right arm.
	/// </summary>
	RightArm,

	/// <summary>
	///     The position update for the left arm.
	/// </summary>
	LeftArm,

	/// <summary>
	///     The position update for the Y-axis.
	/// </summary>
	YAxis,

	/// <summary>
	///     The time parameter of the movement.
	/// </summary>
	Time
}