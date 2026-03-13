namespace Stretcher.Models;

/// <summary>
///     Represents the status of a movement result, indicating whether the movement was successful,
///     required correction, or failed.
/// </summary>
public enum MovementResultStatus
{
    /// <summary>
    ///     Indicates that the movement was successful without any corrections.
    /// </summary>
    Success,

    /// <summary>
    ///     Indicates that the movement was successful after applying corrections.
    /// </summary>
    SuccessAfterCorrection,

    /// <summary>
    ///     Indicates that the movement failed, because it was invalid.
    /// </summary>
    Failure,

    /// <summary>
    ///     Indicates that the movement failed despite attempted correction.
    /// </summary>
    FailureDespiteCorrection,
    
    /// <summary>
    ///     Indicates that the movement was corrected to a zero movement. This happens if
    ///     on of the positional limits is already reached.
    /// </summary>
    CorrectionToNullMovement
}