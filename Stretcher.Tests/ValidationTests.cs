using Stretcher.Manager;
using Stretcher.Models;
using Xunit;
using Stretcher.Tests.TestData;

namespace Stretcher.Tests;

/// <summary>
///     Unit tests for the ValidationManager class.
///     Tests various movement validation scenarios against device constraints and firmware limitations.
/// </summary>
public class ValidationTests
{
    /// <summary>
    ///     Tests the ValidateMove method with various movement scenarios.
    /// </summary>
    /// <param name="rightArm">The current position of the right arm.</param>
    /// <param name="leftArm">The current position of the left arm.</param>
    /// <param name="yAxis">The current position of the Y-axis.</param>
    /// <param name="movement">The Movement struct containing all movement parameters.</param>
    /// <param name="config">The StretcherConfig with device constraints.</param>
    /// <param name="expectedErrors">The expected validation errors.</param>
    /// <param name="finalResult">The final expected Movement Result</param>
    /// <param name="isSetupComplete">Indicates if the setup is completed</param>
    [Theory]
    [MemberData(nameof(ValidationTestData.GetTestCases), MemberType = typeof(ValidationTestData))]
    public void ValidateMovementTest(
        int rightArm,
        int leftArm,
        int yAxis,
        Movement movement,
        StretcherConfig config,
        List<(MovementComponent, ValidationError)> expectedErrors,
        MovementResult finalResult,
        bool isSetupComplete = true)
    {
        var res = ValidationManager.ValidateMove(rightArm, leftArm, yAxis, movement, config, isSetupComplete);
        
        Assert.Equivalent(expectedErrors, res.Errors, strict: true);
        
        res = ValidationManager.CorrectMovement(rightArm, leftArm, yAxis, movement, res, config);
        
        Assert.Equivalent(finalResult, res, strict: true);
    }
}

