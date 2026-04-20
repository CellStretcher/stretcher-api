namespace Stretcher.Models;

/// <summary>
///     Specifies the reason why a movement validation failed.
/// </summary>
public enum ValidationError
{
	/// <summary>
	///     The minimum position limit would be exceeded (desired position below the minimum allowed position).
	/// </summary>
	MinPositionExceeded,

	/// <summary>
	///     The maximum position limit would be exceeded (desired position beyond the maximum allowed position).
	/// </summary>
	MaxPositionExceeded,

	/// <summary>
	///     The maximum time limit was exceeded. The limit is 65535 due a potential overflow in the firmware.
	/// </summary>
	MaxTimeExceeded,

	/// <summary>
	///     The calculated movement speed is below the minimum allowed speed. Either the time is too long or the position
	///     change is too small.
	///     The limit is set by a potential overflow in the firmware when calculating the time between steps.
	/// </summary>
	MinSpeedExceeded,

	/// <summary>
	///     The calculated movement speed exceeds the maximum allowed speed. Either the time is too short or the position
	///     change is too large.
	///     Used values are based on the firmware implementation.
	/// </summary>
	MaxSpeedExceeded,

	/// <summary>
	///     The minimum distance limit between both arms was exceeded. This occurs when they move to close together.
	/// </summary>
	MinDistanceExceeded,

	/// <summary>
	///     Indicates that asymmetric completion of movements is not allowed.
	/// </summary>
	ForbiddenAsymmetricCompletion,
	
	/// <summary>
	///		Indicates that the desired position cannot be reached due to a change in stretch since the position was saved.
	/// </summary>
	PositionNotReachable,
	
	/// <summary>
	///		Indicates that the stretcher is already executing a command
	///		and cannot accept a new one until the current command is completed.
	/// </summary>
	StretcherAlreadyInUse,

	/// <summary>
	///		Indicates that the stretcher is not connected or not initialized
	///		and therefore cannot accept movement commands.
	/// </summary>
	NotConnectedOrNotInitialized
}