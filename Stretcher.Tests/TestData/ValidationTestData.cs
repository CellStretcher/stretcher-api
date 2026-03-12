using Stretcher.Models;
using Xunit;

namespace Stretcher.Tests.TestData;

/// <summary>
///     Contains test data for ValidationTests.
///     Provides various movement scenarios and expected validation results.
/// </summary>
public static class ValidationTestData
{
    /// <summary>
    ///     Gets all test cases for movement validation.
    /// </summary>
    /// <returns>TheoryData containing typed test case parameters.</returns>
    public static TheoryData<int, int, int, Movement, StretcherConfig, List<(MovementComponent, ValidationError)>, MovementResult> GetTestCases()
    {
        var data = new TheoryData<int, int, int, Movement, StretcherConfig, List<(MovementComponent, ValidationError)>, MovementResult>();
        
        var baseConfig = new StretcherConfig()
        {
                LeftArmXMax = 19750,
                LeftArmXMin = 250,
                RightArmXMax = 19750,
                RightArmXMin = 250,
                YMax = 1820,
                YMin = 50,
                MicrometersPerStep = 1f,
                StepsPerMicrometer = 1f,
                GapBetweenArmsRange = 1000f,
                GapThreshold = 1000f,
                LeftMembraneBracketSize = 1000f,
                RightMembraneBracketSize = 1000f,
                AllowAsymmetricCompletion = false,
                AutoCorrectInvalidMovements = true,
                FirmwareOverflowValue = 65536,
                FirmwareMinStepTime = 0.493f,
                FirmwareTimeBase = 0.0016f,
                FirmwareLinearModeSpeedOffset = 290,
                FirmwareSinusoidalModeSpeedOffset = 400
        };

        // No error: small movements within limits
        data.Add(
            10000, // rightArm
            10000, // leftArm
            500,   // yAxis
            new Movement(100, -100, 0, 1000), // small movement
            baseConfig,
            new List<(MovementComponent, ValidationError)>(),
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = [],
                CorrectedMovement = new Movement(100, -100, 0, 1000)
            }
        );

        // Right arm - MaxPositionExceeded
        List<(MovementComponent, ValidationError)> error = [(MovementComponent.RightArm, ValidationError.MaxPositionExceeded)];
        data.Add(
            16000, // rightArm
            10000, // leftArm
            500,   // yAxis
            new Movement(4000, 0, 0, 4000), // 16000 + 4000 = 20000 > 19750
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(3750, 0, 0, 3750)
            }
        );

        // Right arm - MinPositionExceeded
        error = [(MovementComponent.RightArm, ValidationError.MinPositionExceeded)];
        data.Add(
            300,   // rightArm
            10000, // leftArm
            500,   // yAxis
            new Movement(-100, 0, 0, 100), // 300 - 100 = 200 < 250
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(-50, 0, 0, 50)
            }
        );

        // Left arm - MaxPositionExceeded
        error = [(MovementComponent.LeftArm, ValidationError.MaxPositionExceeded)];
        data.Add(
            10000, // rightArm
            16000, // leftArm
            500,   // yAxis
            new Movement(0, 4000, 0, 4000), // 16000 + 4000 = 20000 > 19750
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(0, 3750, 0, 3750)
            }
        );

        // Left arm - MinPositionExceeded
        error = [(MovementComponent.LeftArm, ValidationError.MinPositionExceeded)];
        data.Add(
            10000, // rightArm
            300,   // leftArm
            500,   // yAxis
            new Movement(0, -100, 0, 100), // 300 - 100 = 200 < 250
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(0, -50, 0, 50)
            }
        );

        // Y-axis - MaxPositionExceeded
        error = [(MovementComponent.YAxis, ValidationError.MaxPositionExceeded)];
        data.Add(
            10000, // rightArm
            10000, // leftArm
            1600,  // yAxis
            new Movement(0, 0, 300, 300), // 1600 + 300 = 1900 > 1820
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(0, 0, 220, 220)
            }
        );

        // Y-axis - MinPositionExceeded
        error = [(MovementComponent.YAxis, ValidationError.MinPositionExceeded)];
        data.Add(
            10000, // rightArm
            10000, // leftArm
            100,   // yAxis
            new Movement(0, 0, -100, 100), // 100 - 100 = 0 < 50
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(0, 0, -50, 50)
            }
        );
        
        // BothArms - MinRangeExceeded
        error = [(MovementComponent.BothArms, ValidationError.MinRangeExceeded)];
        data.Add(
            10000, // rightArm
            10000, // leftArm
            100,   // yAxis
            new Movement(-9500, -9500, 0, 9500),
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(-9000, -9000, 0, 9000)
            }
        );

        // Time too short -> MaxSpeedExceeded for arms (time < minTime)
        error = [
            (MovementComponent.RightArm, ValidationError.MaxSpeedExceeded),
            (MovementComponent.LeftArm, ValidationError.MaxSpeedExceeded),
            (MovementComponent.YAxis, ValidationError.MaxSpeedExceeded)
        ];
        data.Add(
            10000, // rightArm
            10000, // leftArm
            800,   // yAxis
            new Movement(400, 400, 400, 100), // time 100 is too short for 400 steps
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(400, 400, 400, (int)Math.Floor(400 * baseConfig.FirmwareMinStepTime))
            }
        );

        // Time too long -> MinSpeedExceeded for all axes
        error = [
            (MovementComponent.RightArm, ValidationError.MinSpeedExceeded),
            (MovementComponent.LeftArm, ValidationError.MinSpeedExceeded),
            (MovementComponent.YAxis, ValidationError.MinSpeedExceeded)
        ];
        data.Add(
            10000, // rightArm
            10000, // leftArm
            800,   // yAxis
            new Movement(400, 400, 400, 60000), // very large time triggers MinSpeedExceeded
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(400, 400, 400, 41954)
            }
        );
        
        // Time overflow -> time > baseConfig.FirmwareOverlowValue
        error = [(MovementComponent.Time, ValidationError.MaxTimeExceeded)];
        data.Add(
            10000, // rightArm
            10000, // leftArm
            800,   // yAxis
            new Movement(5000, 6000, 0, 80000), // very large time triggers MinSpeedExceeded
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(4096, 4915, 0, baseConfig.FirmwareOverflowValue - 1)
            }
        );
        
        // Forbidden asymmetric completion -> Left arm: MaxSpeedExceeded, Right arm: MinSpeedExceeded
        error =
        [
            (MovementComponent.RightArm, ValidationError.MinSpeedExceeded),
            (MovementComponent.LeftArm, ValidationError.MaxSpeedExceeded)
        ];
        List<(MovementComponent, ValidationError)> newError = 
            [(MovementComponent.BothArms, ValidationError.ForbiddenAsymmetricCompletion)];
        data.Add(
            19000, // rightArm
            19000, // leftArm
            800,   // yAxis
            new Movement(-50, -18000, 0, 7000),
            baseConfig,
            error,
            new MovementResult
            {
                Status = MovementResultStatus.FailureDespiteCorrection,
                Errors = error.Concat(newError).ToList(),
                CorrectedMovement = new Movement()
            }
        );
        
        // asymmetric completion -> Left arm: MaxSpeedExceeded, Right arm: MinSpeedExceeded
        error =
        [
            (MovementComponent.RightArm, ValidationError.MinSpeedExceeded),
            (MovementComponent.LeftArm, ValidationError.MaxSpeedExceeded)
        ];
        data.Add(
            19001, // rightArm
            19000, // leftArm
            800,   // yAxis
            new Movement(-50, -18000, 0, 7000),
            baseConfig with { AllowAsymmetricCompletion = true },
            error,
            new MovementResult
            {
                Status = MovementResultStatus.SuccessAfterCorrection,
                Errors = error,
                CorrectedMovement = new Movement(-50, -18000, 0, 5244)
            }
        );
        
        return data;
    }
}
