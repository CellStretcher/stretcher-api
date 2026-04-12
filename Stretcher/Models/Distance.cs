namespace Stretcher.Models;

/// <summary>
///     Represents a movement distance that can be specified either as absolute steps or as a percentage.
/// </summary>
public struct Distance
{
    private int? _steps;
    private float? _percent;

    private Distance(int? steps, float? percent)
    {
        if (!steps.HasValue && !percent.HasValue)
            throw new ArgumentException("Either steps or percent must be provided.");
        
        _steps = steps;
        _percent = percent;
    }

    /// <summary>
    ///     Creates a movement distance from absolute steps.
    /// </summary>
    /// <param name="steps">The number of steps to move (must be positive).</param>
    /// <returns>A new MovementDistance instance initialized with absolute steps.</returns>
    public static Distance FromSteps(int steps)
    {
        return new Distance(steps, null);
    }

    /// <summary>
    ///     Creates a movement distance from a percentage.
    /// </summary>
    /// <param name="percentage">The percentage of the maximum distance (0-100).</param>
    /// <returns>A new MovementDistance instance initialized with a percentage.</returns>
    /// <exception cref="ArgumentException">Thrown when percent is not between 0 and 100.</exception>
    public static Distance FromPercentage(float percentage)
    {
        return new Distance(null, percentage);
    }
    
    /// <summary>
    ///     Inverts the direction of the movement distance.
    /// </summary>
    internal Distance Invert()
    {
        _steps = -_steps;
        _percent = -_percent;

        return this;
    }

    /// <summary>
    ///     Resolves the distance to absolute steps based on the steps corresponding to 100%.
    /// </summary>
    /// <param name="stepsInHundredPercent">The number of steps corresponding to 100%.</param>
    /// <returns>The resolved number of steps.</returns>
    public int Resolve(int stepsInHundredPercent)
    {
        if (_steps.HasValue)
            return _steps.Value;

        if (_percent.HasValue)
            return (int)Math.Round(_percent.Value / 100f * stepsInHundredPercent);

        return 0;
    }
}
