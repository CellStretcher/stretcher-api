namespace Stretcher.Models;

/// <summary>
///     Represents the result of a movement validation, containing the validation status,
///     the affected movement components, and the reasons for any validation failures.
/// </summary>
public record MovementResult
{
	/// <summary>
	///     Indicates whether the movement validation was successful.
	/// </summary>
	public MovementResultStatus Status { get; set; } = MovementResultStatus.Failure;

	/// <summary>
	///     A list of movement components and their associated validation errors.
	///     Empty if validation was successful.
	/// </summary>
	public List<(MovementComponent Component, ValidationError Error)> Errors { get; set; } = [];
	
	/// <summary>
	///     The planned movement before validation, if applicable.
	/// </summary>
	public Movement PlannedMovement { get; set; }
	
	/// <summary>
	///     The corrected movement after correction, if applicable.
	/// </summary>
	public Movement ExecutedMovement { get; set; }

	/// <summary>
	///     Creates a successful movement result.
	/// </summary>
	public static MovementResult Success() => new() { Status = MovementResultStatus.Success };

	/// <summary>
	///     Creates a failed movement result with error(s).
	/// </summary>
	/// <param name="errors">A list of movement components and their validation errors.</param>
	public static MovementResult Failure(List<(MovementComponent Component, ValidationError Error)> errors) => new()
		{
			Status = MovementResultStatus.Failure, 
			Errors = errors
		};
}