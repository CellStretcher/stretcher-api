using Stretcher.Models;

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
    /// <returns>An enumeration of test case parameters including movement, config, and expected errors.</returns>
    public static IEnumerable<object[]> GetTestCases()
    {
        var baseConfig = new StretcherConfig();

        // No error: small movements within limits
        yield return
        [
            10000, // rightArm
            10000, // leftArm
            500,   // yAxis
            new Movement(100, -100, 0, 1000), // small movement
            baseConfig,
            new List<(MovementComponent, ValidationError)>()
        ];

        // Right arm - MaxPositionExceeded
        yield return
        [
            16000, // rightArm
            10000, // leftArm
            500,   // yAxis
            new Movement(4000, 0, 0, 4000), // 16000 + 4000 = 20000 > 19750
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.RightArm, ValidationError.MaxPositionExceeded)
            }
        ];

        // Right arm - MinPositionExceeded
        yield return
        [
            300,   // rightArm
            10000, // leftArm
            500,   // yAxis
            new Movement(-100, 0, 0, 100), // 300 - 100 = 200 < 250
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.RightArm, ValidationError.MinPositionExceeded)
            }
        ];

        // Left arm - MaxPositionExceeded
        yield return
        [
            10000, // rightArm
            16000, // leftArm
            500,   // yAxis
            new Movement(0, 4000, 0, 4000), // 16000 + 4000 = 20000 > 19750
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.LeftArm, ValidationError.MaxPositionExceeded)
            }
        ];

        // Left arm - MinPositionExceeded
        yield return
        [
            10000, // rightArm
            300,   // leftArm
            500,   // yAxis
            new Movement(0, -100, 0, 100), // 300 - 100 = 200 < 250
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.LeftArm, ValidationError.MinPositionExceeded)
            }
        ];

        // Y-axis - MaxPositionExceeded
        yield return
        [
            10000, // rightArm
            10000, // leftArm
            1600,  // yAxis
            new Movement(0, 0, 300, 300), // 1600 + 300 = 1900 > 1820
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.YAxis, ValidationError.MaxPositionExceeded)
            }
        ];

        // Y-axis - MinPositionExceeded
        yield return
        [
            10000, // rightArm
            10000, // leftArm
            100,   // yAxis
            new Movement(0, 0, -100, 100), // 100 - 100 = 0 < 50
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.YAxis, ValidationError.MinPositionExceeded)
            }
        ];
        
        // BothArms - MinRangeExceeded
        yield return
        [
            10000, // rightArm
            10000, // leftArm
            100,   // yAxis
            new Movement(-9500, -9500, 0, 10000),
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.BothArms, ValidationError.MinRangeExceeded)
            }
        ];

        // Time too short -> MaxSpeedExceeded for arms (time < minTime)
        yield return
        [
            10000, // rightArm
            10000, // leftArm
            800,   // yAxis
            new Movement(400, 400, 400, 100), // time 100 is too short for 400 steps
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.RightArm, ValidationError.MaxSpeedExceeded),
                (MovementComponent.LeftArm, ValidationError.MaxSpeedExceeded),
                (MovementComponent.YAxis, ValidationError.MaxSpeedExceeded)
            }
        ];

        // Time too long -> MinSpeedExceeded for all axes
        yield return
        [
            10000, // rightArm
            10000, // leftArm
            800,   // yAxis
            new Movement(400, 400, 400, 60000), // very large time triggers MinSpeedExceeded
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.RightArm, ValidationError.MinSpeedExceeded),
                (MovementComponent.LeftArm, ValidationError.MinSpeedExceeded),
                (MovementComponent.YAxis, ValidationError.MinSpeedExceeded)
            }
        ];
        
        // Time overflow -> time > baseConfig.FirmwareOverlowValue
        yield return
        [
            10000, // rightArm
            10000, // leftArm
            800,   // yAxis
            new Movement(5000, 5000, 0, 80000), // very large time triggers MinSpeedExceeded
            baseConfig,
            new List<(MovementComponent, ValidationError)>
            {
                (MovementComponent.Time, ValidationError.MaxTimeExceeded)
            }
        ];
    }
}
