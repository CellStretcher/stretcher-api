using System.Globalization;
using System.IO.Ports;
using Stretcher.Manager;
using Stretcher.Models;
using Stretcher.Utils;

namespace Stretcher;

/// <summary>
///     The Stretcher class provides methods to control a device via serial communication.
///     It supports movement in multiple directions, initialization, and stretching or contracting operations.
/// </summary>
/// <remarks>
///     This class implements the <see cref="IDisposable" /> interface to ensure proper resource management.
/// </remarks>
/// <param name="serialManager">An instance of <see cref="ISerialManager" /> used for managing serial communication.</param>
public class Stretcher(ISerialManager serialManager, ConfigManager configManager) : IDisposable
{
	/// <summary>
	///     An instance of the <see cref="ConfigManager" /> class used to manage configuration settings
	///     for the stretcher device.
	/// </summary>
	private readonly ConfigManager _configManager = configManager;

	/// <summary>
	///     An instance of the <see cref="SerialManager" /> class used to manage serial communication with the device.
	/// </summary>
	private readonly ISerialManager _serialManager = serialManager;

	/// <summary>
	///     Allows temporary override of the stretcher configuration.
	/// </summary>
	/// <remarks>
	///     When set to a non-null value, this configuration will be used instead of the one from the configuration manager.
	///     Set to <c>null</c> to revert to using the default configuration from <see cref="_configManager"/>.
	///     This is useful for temporarily applying different configuration settings without modifying
	///     the configuration manager's state.
	/// </remarks>
	private StretcherConfig? OverrideStretcherConfig { get; set; } = null;
	
	/// <summary>
	///     Gets the current stretcher configuration from the configuration manager.
	///     Can be manually overridden if needed, otherwise always returns the latest configuration.
	/// </summary>
	private StretcherConfig StretcherConfig => OverrideStretcherConfig ?? _configManager.StretcherConfig;
	
	/// <summary>
	///		The version of the device firmware. Initially set to "Unknown" until retrieved from
	///		the device. Updated when a version response is received from the device.
	/// </summary>
	public string Version { get; private set; } = "Unknown";
	
	/// <summary>
	///		Indicates whether the stretcher has been initialized.
	/// </summary>
	public bool IsInitialized { get; private set; }

	/// <summary>
	///		Indicates whether the initial setup of the stretcher is complete. This includes initialization and mounting the membrane.
	/// </summary>
	/// <remarks>
	///		If <c>true</c>, the gap between the arms (with membrane brackets) will be validated. If <c>false</c> not.
	/// </remarks>
	public bool IsSetupComplete { get; set; } = true;
	
	/// <summary>
	///		The number of steps corresponding to 100%.
	/// </summary> 
	public int StepsInHundredPercent { get; private set; }

	/// <summary>
	///     The position of the left arm.
	/// </summary>
	public int LeftArm { get; internal set; }

	/// <summary>
	///     The position of the right arm.
	/// </summary>
	public int RightArm { get; internal set; }

	/// <summary>
	///     The position of the Y-axis.
	/// </summary>
	public int YAxis { get; internal set; }

	/// <summary>
	///     A callback action that is invoked when errors occur.
	/// </summary>
	public Action<string>? ErrorHandler { get; set; }

	/// <summary>
	///     A callback action that is invoked when data updates occur.
	/// </summary>
	public Action? DataUpdateHandler { get; set; }
	
	/// <summary>
	///     Connects to the device using the specified port name and baud rate.
	/// </summary>
	/// <param name="portName">The name of the serial port to connect to.</param>
	/// <param name="baudRate">The baud rate for the connection (default is 115200).</param>
	public void Connect(string portName, int baudRate = 115200)
    {
        _serialManager.Connect(portName, HandleResponse, baudRate);
    }

	/// <summary>
	///     Sends a command to retrieve the version of the device.
	/// </summary>
	public void GetVersion()
    {
        _serialManager.SendMessage("v");
    }

	/// <summary>
	///     Sends a command to initialize the device.
	/// </summary>
	public void Initialize()
    {
        _serialManager.SendMessage("I");
    }

	/// <summary>
	///     Formats an integer value as a signed 5-digit string.
	/// </summary>
	/// <param name="value">The integer value to format.</param>
	/// <returns>A signed 5-digit string representation of the value.</returns>
	private static string FormatSigned(int value)
    {
        return value < 0 ? $"-{Math.Abs(value):00000}" : $"{value:00000}";
    }

	/// <summary>
	///     Sends a movement command to the device.
	/// </summary>
	/// <param name="movement">A <see cref="Movement" /> struct containing all movement parameters.</param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult SendMove(Movement movement)
    {
        var res = ValidationManager.ValidateMove(RightArm, LeftArm, YAxis, movement, StretcherConfig, IsSetupComplete);
		res.PlannedMovement = movement;

        if (res.Status is MovementResultStatus.Failure)
        {
            if (!StretcherConfig.AutoCorrectInvalidMovements)
                return res;

            res = ValidationManager.CorrectMovement(RightArm, LeftArm, YAxis, movement, res, StretcherConfig);
            if (res.Status is MovementResultStatus.FailureDespiteCorrection or MovementResultStatus.CorrectionToNullMovement)
                return res;

            movement = res.ExecutedMovement;
        }

        var moveMode = movement.IsLinearMode ? "L" : "S";
        // The first value of the command controls the right arm, second the left arm, third the Y-axis
        var msg = $"M;{moveMode};" +
                  $"{FormatSigned(movement.RightX)};" +
                  $"{FormatSigned(movement.LeftX)};" +
                  $"{FormatSigned(movement.Y)};" +
                  $"{movement.Time:00000}";
        _serialManager.SendMessage(msg);
        return res with { ExecutedMovement = movement };
    }
	
	/// <summary>
	///     Sends a command to retrieve the current status of the device, including the positions of the arms.
	/// </summary>
	/// <remarks>
	///		This method can be used to check whether the device is initialized.
	/// </remarks>
	public void GetStatus()
	{
		_serialManager.SendMessage("s");
	}

	/// <summary>
	///		Moves the arms to the left by the specified distance.
	/// </summary>
	/// <param name="leftX">The distance to move to the left.</param>
	/// <param name="time">The duration of the movement.</param>
	/// <param name="controlMode">
	///     Arm(s) affected by the movement
	///     (default: <see cref="ControlMode.BothArms" />).
	/// </param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult MoveLeft(Distance leftX, Time time, ControlMode controlMode = ControlMode.BothArms,
        bool isLinearMode = true)
    {
        var resolvedLeftX = leftX.Resolve(StepsInHundredPercent);
        var resolvedTime = time.Resolve(StretcherUtils.GetMaxSpeedTime(resolvedLeftX, StretcherConfig), 
            StretcherUtils.GetMinSpeedTime(resolvedLeftX, isLinearMode, StretcherConfig), StretcherConfig);
        
        switch (controlMode)
        {
            case ControlMode.LeftArm:
                return SendMove(new Movement(0, resolvedLeftX, 0, resolvedTime, isLinearMode));
            case ControlMode.RightArm:
                return SendMove(new Movement(-resolvedLeftX, 0, 0, resolvedTime, isLinearMode));
            case ControlMode.BothArms:
                return SendMove(new Movement(-resolvedLeftX, resolvedLeftX, 0, resolvedTime, isLinearMode));
            default:
                return new MovementResult();
        }
    }

	/// <summary>
	///		Moves the arms to the right by the specified distance.
	/// </summary>
	/// <param name="rightX">The distance to move to the right.</param>
	/// <param name="time">The duration of the movement.</param>
	/// <param name="controlMode">
	///     Arm(s) affected by the movement
	///     (default: <see cref="ControlMode.BothArms" />).
	/// </param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult MoveRight(Distance rightX, Time time, ControlMode controlMode = ControlMode.BothArms,
        bool isLinearMode = true)
    {
        return MoveLeft(rightX.Invert(), time, controlMode, isLinearMode);
    }

	/// <summary>
	///		Moves the arms forward by the specified distance.
	/// </summary>
	/// <param name="y">The distance to move forward.</param>
	/// <param name="time">The duration of the movement.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult MoveForward(Distance y, Time time, bool isLinearMode = true)
    {
        var resolvedY = y.Resolve(StretcherConfig.YMax - StretcherConfig.YMin);
        var resolvedTime = time.Resolve(StretcherUtils.GetMaxSpeedTime(resolvedY, StretcherConfig), 
            StretcherUtils.GetMinSpeedTime(resolvedY, isLinearMode, StretcherConfig), StretcherConfig);
        return SendMove(new Movement(0, 0, -resolvedY, resolvedTime, isLinearMode));
    }

	/// <summary>
	///		Moves the arms backward by the specified distance.
	/// </summary>
	/// <param name="y">The distance to move backward.</param>
	/// <param name="time">The duration of the movement.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult MoveBackward(Distance y, Time time, bool isLinearMode = true)
    {
        return MoveForward(y.Invert(), time, isLinearMode);
    }

	/// <summary>
	///     Stretches the arms outward symmetrically.
	/// </summary>
	/// <param name="stretchX">The distance for each arm to stretch.</param>
	/// <param name="time">The duration of the stretch.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult Stretch(Distance stretchX, Time time, bool isLinearMode = true)
    {
        var resolvedStretchX = stretchX.Resolve(StepsInHundredPercent);
        var resolvedTime = time.Resolve(StretcherUtils.GetMaxSpeedTime(resolvedStretchX / 2, StretcherConfig), 
            StretcherUtils.GetMinSpeedTime(resolvedStretchX / 2, isLinearMode, StretcherConfig), StretcherConfig);
        return SendMove(new Movement(resolvedStretchX / 2, resolvedStretchX / 2, 0, resolvedTime, isLinearMode));
    }

	/// <summary>
	///     Stretches the arms outward while maintaining the current membrane position.
	/// </summary>
	/// <remarks>
	///     The stretch distance is distributed between the left and right arms based on
	///     their current positions, the configured gap between the arms, and the membrane
	///     bracket sizes. This ensures that the membrane remains centered during stretching,
	///     even if the arms are not symmetrically positioned.
	/// </remarks>
	/// <param name="stretchX">The distance to distribute between both arms.</param>
	/// <param name="time">The duration of the stretch movement.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal movement (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult StretchBalanced(Distance stretchX, Time time, bool isLinearMode = true)
    {
        var resolvedStretchX = stretchX.Resolve(StepsInHundredPercent);
        
        var gap = StretcherConfig.GapBetweenArmsRange * StretcherConfig.StepsPerMicrometer;
        var leftBracketSize = StretcherConfig.LeftMembraneBracketSize * StretcherConfig.StepsPerMicrometer;
        var rightBracketSize = StretcherConfig.RightMembraneBracketSize * StretcherConfig.StepsPerMicrometer;

        var currentPositionRatio = (LeftArm + gap / 2 - leftBracketSize) /
                                   (RightArm + LeftArm + gap - leftBracketSize - rightBracketSize);

        var leftArmStretchX = (int)Math.Round(resolvedStretchX * currentPositionRatio);
        var rightArmStretchX = resolvedStretchX - leftArmStretchX;
        
        var resolvedTime = time.Resolve(
	        StretcherUtils.GetMaxSpeedTime(Math.Max(leftArmStretchX, rightArmStretchX), StretcherConfig), 
	        StretcherUtils.GetMinSpeedTime(Math.Min(leftArmStretchX, rightArmStretchX), isLinearMode, StretcherConfig),
	        StretcherConfig);

        return SendMove(new Movement(rightArmStretchX, leftArmStretchX, 0, resolvedTime, isLinearMode));
    }

	/// <summary>
	///     Contracts the arms inward symmetrically.
	/// </summary>
	/// <param name="contractX">The distance to contract.</param>
	/// <param name="time">The duration of the contract.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult Contract(Distance contractX, Time time, bool isLinearMode = true)
    {
        return Stretch(contractX.Invert(), time, isLinearMode);
    }

	/// <summary>
	///     Contracts the arms inward while maintaining the current membrane position.
	/// </summary>
	/// <remarks>
	///     This method is the inverse of <see cref="StretchBalanced" /> and distributes
	///     the contraction distance proportionally between both arms to keep the membrane
	///     centered.
	/// </remarks>
	/// <param name="contractX">The total contraction distance to distribute between both arms.</param>
	/// <param name="time">The duration of the contraction movement.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal movement (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult ContractBalanced(Distance contractX, Time time, bool isLinearMode = true)
    {
        return StretchBalanced(contractX.Invert(), time, isLinearMode);
    }

	/// <summary>
	///     Sends a command to stop any ongoing movement of the device.
	///     After usage, the stretcher must be re-initialized.
	/// </summary>
	public void Stop()
    {
        _serialManager.SendMessage("H");
    }

	/// <summary>
	///     Handles the response received from the serial port.
	/// </summary>
	/// <param name="sender">The source of the event, typically the serial port.</param>
	/// <param name="e">The event arguments containing data about the received serial data.</param>
	private void HandleResponse(object sender, SerialDataReceivedEventArgs e)
    {
        var data = ((SerialPort)sender).ReadTo("\u0003");

        if (string.IsNullOrWhiteSpace(data))
            return;

        if (data.StartsWith('\u0002'))
            data = data[1..];

        ApiLog.Log.Debug("Received data from device: {0}", data.Trim());

        switch (data.ElementAt(0))
        {
            case 'v':
	            Version = data[1..].Trim();
                ApiLog.Log.Information("Device version: {0}", data[1..].Trim());
                DataUpdateHandler?.Invoke();

                break;
            case 's':
            case 'R':
                try
                {
                    var motorPositions = data[1..].Trim().Split(';');
                    if (motorPositions.Length < 3)
                        throw new IOException("Invalid motor positions format.");
					
                    if (!IsInitialized)
	                    IsInitialized = true;
                    
                    // The first value of motorPositions represents the right arm, second the left arm, third the Y-axis
                    RightArm = int.Parse(motorPositions[0], CultureInfo.InvariantCulture);
                    LeftArm = int.Parse(motorPositions[1], CultureInfo.InvariantCulture);
                    YAxis = int.Parse(motorPositions[2], CultureInfo.InvariantCulture);

                    DataUpdateHandler?.Invoke();
                }
                catch (Exception)
                {
                    ApiLog.Log.Fatal("Error parsing motor positions: {0}", data.Trim());

                    ErrorHandler?.Invoke("The stretcher did not update its positions and must be re-initialized.");
                }

                break;
            case 'E':
            {
                ApiLog.Log.Fatal("The stretcher reported an error: {0}", data.Trim());

                ErrorHandler?.Invoke("The stretcher reported an error and must be re-initialized.");
                break;
            }
        }
    }

	/// <summary>
	///     Calculates and sets the number of steps corresponding to the current arm positions as 100%.
	/// </summary>
	/// <remarks>
	///		This value is used to resolve percentage-based distances to absolute steps in movement commands.
	/// </remarks>
	public void SetHundredPercent()
	{
		var gap = StretcherConfig.GapBetweenArmsRange * StretcherConfig.StepsPerMicrometer;
		var leftBracketSize = StretcherConfig.LeftMembraneBracketSize * StretcherConfig.StepsPerMicrometer;
		var rightBracketSize = StretcherConfig.RightMembraneBracketSize * StretcherConfig.StepsPerMicrometer;
		
		StepsInHundredPercent = (int)Math.Round(RightArm + LeftArm + gap - leftBracketSize - rightBracketSize);
	}

	/// <summary>
	///		Releases all resources used by the <see cref="Stretcher"/> instance.
	/// </summary>
	/// <remarks>
	///		This method disposes the underlying <see cref="ISerialManager"/> and suppresses
	///		finalization of the current object. After calling this method, the instance
	///		should no longer be used.
	/// </remarks>
	void IDisposable.Dispose()
	{
		((IDisposable)_serialManager).Dispose();
		GC.SuppressFinalize(this);
	}
}