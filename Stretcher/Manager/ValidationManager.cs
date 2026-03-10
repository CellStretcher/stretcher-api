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
	/// <param name="rightArm">The current position of the right arm.</param>
	/// <param name="leftArm">The current position of the left arm.</param>
	/// <param name="yAxis">The current position of the Y-axis.</param>
	/// <param name="rightX">The number of movement steps for the right arm.</param>
	/// <param name="leftX">The number of movement steps for the left arm.</param>
	/// <param name="y">The movement steps for the Y-axis.</param>
	/// <param name="time">The duration of the movement in milliseconds.</param>
	/// <param name="config">The stretcher configuration containing limit values.</param>
	/// <param name="isLinearMode">Indicates whether the movement uses linear (true) or sinusoidal (false) motion.</param>
	/// <returns>A ValidationResult indicating success or containing a list of all errors encountered.</returns>
	public static MovementResult ValidateMove(
        StretcherConfig config,
        int rightArm,
        int leftArm,
        int yAxis,
        int rightX,
        int leftX,
        int y,
        int time,
        bool isLinearMode = true)
    {
        const int overflowValue = 65536;
        var errors = new List<(MovementComponent Component, ValidationError Error)>();

        // Validate right arm position limits
        if (rightArm + rightX < config.RightArmXMin)
            errors.Add((MovementComponent.RightArm, ValidationError.MinPositionExceeded));

        if (rightArm + rightX > config.RightArmXMax)
            errors.Add((MovementComponent.RightArm, ValidationError.MaxPositionExceeded));

        // Validate left arm position limits
        if (leftArm + leftX < config.LeftArmXMin)
            errors.Add((MovementComponent.LeftArm, ValidationError.MinPositionExceeded));

        if (leftArm + leftX > config.LeftArmXMax)
            errors.Add((MovementComponent.LeftArm, ValidationError.MaxPositionExceeded));

        // Validate Y-axis position limits
        if (yAxis + y < config.YMin)
            errors.Add((MovementComponent.YAxis, ValidationError.MinPositionExceeded));

        if (yAxis + y > config.YMax)
            errors.Add((MovementComponent.YAxis, ValidationError.MaxPositionExceeded));
        
        // Validate gap between arms to prevent collision
        var actualGap = rightArm + rightX + leftArm + leftX + config.GapBetweenArmsRange * config.StepsPerMicrometer;
        var minGap = (config.LeftMembraneBracketSize + config.RightMembraneBracketSize) * config.StepsPerMicrometer + config.GapThreshold;
        if (actualGap < minGap)
            errors.Add((MovementComponent.BothArms, ValidationError.MinRangeExceeded));
            
        // Validate overall time parameter
        if (time <= 0)
            errors.Add((MovementComponent.Time, ValidationError.MinTimeExceeded));

        if (time >= overflowValue)
            errors.Add((MovementComponent.Time, ValidationError.MaxTimeExceeded));

        // Validate right arm movement constraints
        if (GetTimeBase(Math.Abs(rightX), time, isLinearMode) >= overflowValue)
            errors.Add((MovementComponent.RightArm, ValidationError.MinSpeedExceeded));

        if (GetMinTime(Math.Abs(rightX)) > time)
            errors.Add((MovementComponent.RightArm, ValidationError.MaxSpeedExceeded));

        // Validate left arm movement constraints
        if (GetTimeBase(Math.Abs(leftX), time, isLinearMode) >= overflowValue)
            errors.Add((MovementComponent.LeftArm, ValidationError.MinSpeedExceeded));

        if (GetMinTime(Math.Abs(leftX)) > time)
            errors.Add((MovementComponent.LeftArm, ValidationError.MaxSpeedExceeded));

        // Validate Y-axis movement constraints
        if (GetTimeBase(Math.Abs(y), time, isLinearMode) >= overflowValue)
            errors.Add((MovementComponent.YAxis, ValidationError.MinSpeedExceeded));

        if (GetMinTime(Math.Abs(y)) > time)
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