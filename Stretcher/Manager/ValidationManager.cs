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
    /// <param name="movement">The <see cref="Movement" /> struct containing all movement parameters.</param>
    /// <param name="config">The stretcher configuration containing limit values.</param>
    /// <param name="isSetupComplete">Indicates whether the stretcher setup is complete and the membrane is mounted</param>
    /// <returns>A ValidationResult indicating success or containing a list of all errors encountered.</returns>
    public static MovementResult ValidateMove(
        int rightArm,
        int leftArm,
        int yAxis,
        Movement movement,
        StretcherConfig config,
        bool isSetupComplete = true
        )
    {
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
        if (isSetupComplete)
        {
            var actualGap = rightArm + movement.RightX + leftArm + movement.LeftX +
                            config.GapBetweenArmsRange * config.StepsPerMicrometer;
            var minGap = (config.LeftMembraneBracketSize + config.RightMembraneBracketSize + config.GapThreshold) *
                         config.StepsPerMicrometer;
            if (actualGap < minGap)
                errors.Add((MovementComponent.BothArms, ValidationError.MinDistanceExceeded));
        }
        
        // Validate gap between arm mounts to prevent collision
        if (rightArm + movement.RightX + leftArm + movement.LeftX < config.MinDistanceBetweenArmMounts)
            errors.Add((MovementComponent.ArmMounts, ValidationError.MinDistanceExceeded));

        // Validate overall time parameter
        if (movement.Time >= config.FirmwareOverflowValue)
            errors.Add((MovementComponent.Time, ValidationError.MaxTimeExceeded));

        // Validate right arm movement constraints
        if (GetMinSpeedTime(Math.Abs(movement.RightX), movement.IsLinearMode, config, false) < movement.Time)
            errors.Add((MovementComponent.RightArm, ValidationError.MinSpeedExceeded));

        if (GetMaxSpeedTime(Math.Abs(movement.RightX), config) > movement.Time)
            errors.Add((MovementComponent.RightArm, ValidationError.MaxSpeedExceeded));

        // Validate left arm movement constraints
        if (GetMinSpeedTime(Math.Abs(movement.LeftX), movement.IsLinearMode, config, false) < movement.Time)
            errors.Add((MovementComponent.LeftArm, ValidationError.MinSpeedExceeded));

        if (GetMaxSpeedTime(Math.Abs(movement.LeftX), config) > movement.Time)
            errors.Add((MovementComponent.LeftArm, ValidationError.MaxSpeedExceeded));

        // Validate Y-axis movement constraints
        if (GetMinSpeedTime(Math.Abs(movement.Y), movement.IsLinearMode, config, false) < movement.Time)
            errors.Add((MovementComponent.YAxis, ValidationError.MinSpeedExceeded));

        if (GetMaxSpeedTime(Math.Abs(movement.Y), config) > movement.Time)
            errors.Add((MovementComponent.YAxis, ValidationError.MaxSpeedExceeded));

        // Return success if no errors, otherwise return failure with all errors
        if (errors.Count == 0)
            return MovementResult.Success();

        return MovementResult.Failure(errors);
    }

    /// <summary>
    ///     Attempts to correct an invalid movement by scaling or correcting the movement parameters
    ///     to comply with device constraints. This method analyzes validation errors
    ///     and adjusts the movement values to bring them within acceptable limits.
    /// </summary>
    /// <remarks>
    ///     If the movement contains conflicting errors (MaxSpeedExceeded and MinSpeedExceeded)
    ///     and asymmetric completion is not allowed, the correction will fail.
    /// </remarks>
    /// <param name="rightArm">The current position of the right arm.</param>
    /// <param name="leftArm">The current position of the left arm.</param>
    /// <param name="yAxis">The current position of the Y-axis.</param>
    /// <param name="movement">The <see cref="Movement" /> struct containing the original movement parameters.</param>
    /// <param name="result">The <see cref="MovementResult" /> containing validation errors to be corrected.</param>
    /// <param name="config">The stretcher configuration containing limit values.</param>
    /// <returns>
    ///     A <see cref="MovementResult" /> with status indicating success after correction or failure if correction was
    ///     impossible.
    /// </returns>
    public static MovementResult CorrectMovement(
        int rightArm,
        int leftArm,
        int yAxis,
        Movement movement,
        MovementResult result,
        StretcherConfig config)
    {
        var scaleFactors = GetScaleFactors(rightArm, leftArm, yAxis, movement, result, config);
        var scaledMovement = ScaleMovement(movement, scaleFactors.Min());

        var errors = result.Errors
            .Select(e => e.Error)
            .ToList();

        if (errors.Contains(ValidationError.MaxSpeedExceeded))
        {
            var max = new[] { scaledMovement.RightX, scaledMovement.LeftX, scaledMovement.Y }
                .Select(Math.Abs)
                .Max();
            scaledMovement.Time = GetMaxSpeedTime(max, config);
        }
        
        var newErrors = ValidateMove(rightArm, leftArm, yAxis, scaledMovement, config)
            .Errors
            .Select(e => e.Error)
            .ToList();
        
        if (errors.Contains(ValidationError.MinSpeedExceeded) || newErrors.Contains(ValidationError.MinSpeedExceeded))
        {
            var minList = new[] { scaledMovement.RightX, scaledMovement.LeftX, scaledMovement.Y }
                .Select(Math.Abs)
                .Where(m => m != 0)
                .ToList();
            var min = minList.Count > 0 ? minList.Min() : 0;
            
            scaledMovement.Time = GetMinSpeedTime(min, movement.IsLinearMode, config);
            
            newErrors = ValidateMove(rightArm, leftArm, yAxis, scaledMovement, config)
                .Errors
                .Select(e => e.Error)
                .ToList();
            
            if ((errors.Contains(ValidationError.MaxSpeedExceeded) || newErrors.Contains(ValidationError.MaxSpeedExceeded)) && 
                !config.AllowAsymmetricCompletion)
            {
                result.Errors.Add((MovementComponent.BothArms, ValidationError.ForbiddenAsymmetricCompletion));
                return result with { Status = MovementResultStatus.FailureDespiteCorrection };
            }
        }
        
        if (scaledMovement is { RightX: 0, LeftX: 0, Y: 0 })
             return result with { Status = MovementResultStatus.CorrectionToNullMovement };

        return result with
        {
            Status = MovementResultStatus.SuccessAfterCorrection,
            ExecutedMovement = scaledMovement,
        };
    }

    /// <summary>
    ///     Calculates the maximum time allowed for a movement to achieve the minimum speed constraint.
    ///     This is derived from the stretcher firmware's minimum speed limitations.
    /// </summary>
    /// <param name="steps">The number of steps to move.</param>
    /// <param name="isLinearMode">Indicates whether to use linear (true) or sinusoidal (false) motion profile.</param>
    /// <param name="config">The stretcher configuration containing firmware constants.</param>
    /// <param name="clamp">
    ///     If <c>true</c>, the calculated time will be clamped to the range between 0 and
    ///     the maximum allowable firmware overflow value minus 1. If <c>false</c>, the
    ///     calculated time will not be clamped (default: <c>true</c>).
    /// </param>
    /// <returns>The maximum time in milliseconds that allows the movement to stay within minimum speed limits.</returns>
    private static int GetMinSpeedTime(int steps, bool isLinearMode, StretcherConfig config, bool clamp = true)
    {
        int time;
        if (steps == 0)
        {
            time = int.MaxValue;
        }
        else
        {
            var v = config.FirmwareOverflowValue - 1 -
                    (isLinearMode ? config.FirmwareLinearModeSpeedOffset : config.FirmwareSinusoidalModeSpeedOffset);

            time = (int)Math.Floor(v * (config.FirmwareTimeBase * steps) + config.FirmwareMinStepTime * steps);
        }

        return clamp ? Math.Clamp(time, 0, config.FirmwareOverflowValue - 1) : time;
    }

    /// <summary>
    ///     Calculates the minimum time required for a movement based on the maximum speed constraint.
    ///     This ensures the movement does not exceed the maximum allowable speed.
    /// </summary>
    /// <param name="steps">The number of steps to move.</param>
    /// <param name="config">The stretcher configuration containing firmware constants.</param>
    /// <param name="clamp">
    ///     If <c>true</c>, the calculated time will be clamped to the range between 0 and
    ///     the maximum allowable firmware overflow value minus 1. If <c>false</c>, the
    ///     calculated time will not be clamped (default: <c>true</c>).
    /// </param>
    /// <returns>The minimum time in milliseconds required to keep the movement within maximum speed limits.</returns>
    private static int GetMaxSpeedTime(int steps, StretcherConfig config, bool clamp = true)
    {
        // Derived from stretcher firmware
        var maxSpeedTime = (int)Math.Floor(config.FirmwareMinStepTime * steps + 0.2f - 1e-5f);
        return clamp ? Math.Clamp(maxSpeedTime, 0, config.FirmwareOverflowValue - 1) : maxSpeedTime;
    }

    /// <summary>
    ///     Calculates scale factors for correcting a movement based on validation errors.
    /// </summary>
    /// <remarks>
    ///     The method analyzes position limit violations, range violations, and time violations
    ///     to compute appropriate scaling factors. The most restricting factor should be used for the final correction.
    /// </remarks>
    /// <param name="rightArm">The current position of the right arm.</param>
    /// <param name="leftArm">The current position of the left arm.</param>
    /// <param name="yAxis">The current position of the Y-axis.</param>
    /// <param name="movement">The <see cref="Movement" /> struct containing movement parameters.</param>
    /// <param name="result">The <see cref="MovementResult" /> containing validation errors.</param>
    /// <param name="config">The stretcher configuration containing limit values.</param>
    /// <returns>A list of scale factors between 0 and 1 for correcting the movement.</returns>
    private static List<float> GetScaleFactors(
        int rightArm,
        int leftArm,
        int yAxis,
        Movement movement,
        MovementResult result,
        StretcherConfig config)
    {
        List<float> scaleFactors = [1f];
        foreach (var error in result.Errors)
        {
            if (error.Error is ValidationError.MinPositionExceeded or ValidationError.MaxPositionExceeded)
            {
                var (position, movementValue) = error.Component switch
                {
                    MovementComponent.RightArm => (rightArm + movement.RightX, movement.RightX),
                    MovementComponent.LeftArm => (leftArm + movement.LeftX, movement.LeftX),
                    MovementComponent.YAxis => (yAxis + movement.Y, movement.Y),
                    _ => (0, 0)
                };

                var limit = error switch
                {
                    (MovementComponent.RightArm, ValidationError.MinPositionExceeded) => config.RightArmXMin,
                    (MovementComponent.RightArm, ValidationError.MaxPositionExceeded) => config.RightArmXMax,
                    (MovementComponent.LeftArm, ValidationError.MinPositionExceeded) => config.LeftArmXMin,
                    (MovementComponent.LeftArm, ValidationError.MaxPositionExceeded) => config.LeftArmXMax,
                    (MovementComponent.YAxis, ValidationError.MinPositionExceeded) => config.YMin,
                    (MovementComponent.YAxis, ValidationError.MaxPositionExceeded) => config.YMax,
                    _ => 0
                };

                if (movementValue == 0)
                    continue;

                scaleFactors.Add(Math.Clamp(1 - Math.Abs((position - limit) / (float)movementValue), 0, 1));
            }

            if (error is (MovementComponent.BothArms, ValidationError.MinDistanceExceeded))
            {
                var actualGap = rightArm + movement.RightX + leftArm + movement.LeftX +
                                config.GapBetweenArmsRange * config.StepsPerMicrometer;
                var minGap = (config.LeftMembraneBracketSize + config.RightMembraneBracketSize + config.GapThreshold) *
                             config.StepsPerMicrometer;
                var totalMovement = movement.RightX + movement.LeftX;

                if (totalMovement == 0)
                    continue;

                scaleFactors.Add(Math.Clamp(1 - Math.Abs((actualGap - minGap) / totalMovement), 0, 1));
            }
            
            if (error is (MovementComponent.ArmMounts, ValidationError.MinDistanceExceeded))
            {
                var actualDistance = rightArm + movement.RightX + leftArm + movement.LeftX;
                var totalMovement = movement.RightX + movement.LeftX;

                if (totalMovement == 0)
                    continue;

                scaleFactors.Add(
                    Math.Clamp(1 - Math.Abs((config.MinDistanceBetweenArmMounts - actualDistance) / (float)totalMovement), 0, 1));
            }

            if (error.Error is ValidationError.MaxTimeExceeded)
            {
                if (movement.Time <= 0)
                    continue;
                scaleFactors.Add(Math.Clamp((config.FirmwareOverflowValue - 1) / (float)movement.Time, 0, 1));
            }
        }

        return scaleFactors;
    }

    /// <summary>
    ///     Scales a movement by multiplying all its parameters by a scale factor.
    ///     This is used to adjust movements to comply with device constraints while
    ///     maintaining the movement's direction and profile.
    /// </summary>
    /// <param name="movement">The original <see cref="Movement" /> struct to be scaled.</param>
    /// <param name="scaleFactor">The scale factor to apply (typically between 0 and 1).</param>
    /// <returns>A new <see cref="Movement" /> with scaled parameters.</returns>
    private static Movement ScaleMovement(Movement movement, float scaleFactor)
    {
        return new Movement(
            (int)Math.Round(movement.RightX * scaleFactor),
            (int)Math.Round(movement.LeftX * scaleFactor),
            (int)Math.Round(movement.Y * scaleFactor),
            (int)Math.Round(movement.Time * scaleFactor),
            movement.IsLinearMode);
    }
}