using Stretcher.Models;

namespace Stretcher.Manager;

/// <summary>
///     Provides validation functionality for movement commands in the Stretcher device.
///     This static class validates movement parameters against configuration constraints
///     and firmware limitations.
/// </summary>
public static class ValidationManager
{
	/// <summary>
	///     Validates a movement command against position limits, time constraints, and speed limitations.
	///     Performs all validations and collects all validation errors found.
	/// </summary>
	/// <param name="config">The stretcher configuration containing limit values.</param>
	/// <param name="rightArm">The current position of the right arm.</param>
	/// <param name="leftArm">The current position of the left arm.</param>
	/// <param name="yAxis">The current position of the Y-axis.</param>
	/// <param name="movement">The <see cref="Movement"/> struct containing all movement parameters.</param>
	/// <returns>A ValidationResult indicating success or containing a list of all errors encountered.</returns>
	public static MovementResult ValidateMove(
        StretcherConfig config,
        int rightArm,
        int leftArm,
        int yAxis,
        Movement movement)
    {
        const int overflowValue = 65536;
        var errors = new List<(MovementComponent Component, ValidationError Error)>();

        // Validate right arm position limits
        if (rightArm + movement.RightX < config.RightArmXMin)
            errors.Add((MovementComponent.RightArm, ValidationError.MinPositionExceeded));

        if (rightArm + movement.RightX > config.RightArmXMax)
            errors.Add((MovementComponent.RightArm, ValidationError.MaxPositionExceeded));

        // Validate left arm position limits
        if (leftArm + movement.LeftX < config.LeftArmXMin)
            errors.Add((MovementComponent.LeftArm, ValidationError.MinPositionExceeded));

        if (leftArm + movement.LeftX > config.LeftArmXMax)
            errors.Add((MovementComponent.LeftArm, ValidationError.MaxPositionExceeded));

        // Validate Y-axis position limits
        if (yAxis + movement.Y < config.YMin)
            errors.Add((MovementComponent.YAxis, ValidationError.MinPositionExceeded));

        if (yAxis + movement.Y > config.YMax)
            errors.Add((MovementComponent.YAxis, ValidationError.MaxPositionExceeded));
        
        // Validate gap between arms to prevent collision
        var actualGap = rightArm + movement.RightX + leftArm + movement.LeftX + config.GapBetweenArmsRange * config.StepsPerMicrometer;
        var minGap = (config.LeftMembraneBracketSize + config.RightMembraneBracketSize) * config.StepsPerMicrometer + config.GapThreshold;
        if (actualGap < minGap)
            errors.Add((MovementComponent.BothArms, ValidationError.MinRangeExceeded));
            
        // Validate overall time parameter
        if (movement.Time <= 0)
            errors.Add((MovementComponent.Time, ValidationError.MinTimeExceeded));

        if (movement.Time >= overflowValue)
            errors.Add((MovementComponent.Time, ValidationError.MaxTimeExceeded));

        // Validate right arm movement constraints
        if (GetTimeBase(Math.Abs(movement.RightX), movement.Time, movement.IsLinearMode) >= overflowValue)
            errors.Add((MovementComponent.RightArm, ValidationError.MinSpeedExceeded));

        if (GetMinTime(Math.Abs(movement.RightX)) > movement.Time)
            errors.Add((MovementComponent.RightArm, ValidationError.MaxSpeedExceeded));

        // Validate left arm movement constraints
        if (GetTimeBase(Math.Abs(movement.LeftX), movement.Time, movement.IsLinearMode) >= overflowValue)
            errors.Add((MovementComponent.LeftArm, ValidationError.MinSpeedExceeded));

        if (GetMinTime(Math.Abs(movement.LeftX)) > movement.Time)
            errors.Add((MovementComponent.LeftArm, ValidationError.MaxSpeedExceeded));

        // Validate Y-axis movement constraints
        if (GetTimeBase(Math.Abs(movement.Y), movement.Time, movement.IsLinearMode) >= overflowValue)
            errors.Add((MovementComponent.YAxis, ValidationError.MinSpeedExceeded));

        if (GetMinTime(Math.Abs(movement.Y)) > movement.Time)
            errors.Add((MovementComponent.YAxis, ValidationError.MaxSpeedExceeded));

        // Return success if no errors, otherwise return failure with all errors
        if (errors.Count == 0)
            return MovementResult.Success();

        return MovementResult.Failure(errors);
    }

	/// <summary>
	///     Calculates the minimum time required for a movement based on distance.
	///     This is derived from stretcher firmware constants.
	/// </summary>
	/// <param name="steps">The number of steps to move.</param>
	/// <returns>The minimum time in milliseconds required for the movement.</returns>
	private static float GetMinTime(int steps)
    {
        // Constants from stretcher firmware
        return 0.493f * steps + 0.2f;
    }

	/// <summary>
	///     Calculates the time base value for a movement, which determines the actual speed.
	///     This mimics the time shift calculation from the stretcher firmware.
	/// </summary>
	/// <param name="steps">The number of steps to move.</param>
	/// <param name="time">The desired movement duration in milliseconds.</param>
	/// <param name="isLinearMode">Indicates whether to use linear (true) or sinusoidal (false) motion profile.</param>
	/// <returns>The calculated time base value used by the firmware.</returns>
	private static float GetTimeBase(int steps, int time, bool isLinearMode)
    {
        // Values from stretcher firmware
        const float tst = 0.493f;
        const float tBase = 0.0016f;

        // Mimics the time shift calculation from the stretcher firmware
        var diff = time - tst * steps;
        var timeShift = diff < 0.2 ? 0 : diff / (tBase * steps);

        // constant values from stretcher firmware
        var timeBase = isLinearMode ? 290 + timeShift : 400 + timeShift;

        return timeBase;
    }
}