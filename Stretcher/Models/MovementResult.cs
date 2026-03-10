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
	public bool IsValid { get; set; }

	/// <summary>
	///     A list of movement components and their associated validation errors.
	///     Empty if validation was successful.
	/// </summary>
	public List<(MovementComponent Component, ValidationError Error)> Errors { get; set; } = [];

	/// <summary>
	///     Creates a successful movement result.
	/// </summary>
	public static MovementResult Success() => new() { IsValid = true };

	/// <summary>
	///     Creates a failed movement result with error(s).
	/// </summary>
	/// <param name="errors">A list of movement components and their validation errors.</param>
	public static MovementResult Failure(List<(MovementComponent Component, ValidationError Error)> errors) => new()
		{
			IsValid = false, 
			Errors = errors
		};
}