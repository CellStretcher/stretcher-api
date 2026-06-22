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
public class Stretcher : IDisposable
{
	/// <summary>
	///     An instance of the <see cref="ConfigManager" /> class used to manage configuration settings
	///     for the stretcher device.
	/// </summary>
	private readonly ConfigManager _configManager;

	/// <summary>
	///     An instance of the <see cref="SerialManager" /> class used to manage serial communication with the device.
	/// </summary>
	private ISerialManager _serialManager;

	/// <summary>
	///		Represents the current state of the stretcher device,
	///		including its operational state and whether the membrane is mounted.
	/// </summary>
	public StretcherState State { get; }

	/// <summary>
	///     Initializes a new instance of the <see cref="Stretcher"/> class.
	/// </summary>
	/// <param name="serialManager">An instance of <see cref="ISerialManager" /> used for managing serial communication.</param>
	/// <param name="configManager">An instance of <see cref="ConfigManager" /> used for managing configuration settings.</param>
	public Stretcher(ISerialManager serialManager, ConfigManager configManager)
	{
		_serialManager = serialManager;
		_configManager = configManager;

		// The probe reads the _serialManager field (not the constructor parameter), so State
		// always reflects the manager currently in use, even after SetSerialManager swaps it.
		State = new StretcherState(() => _serialManager.IsConnected);
	}

	/// <summary>
	///     Allows temporary override of the stretcher configuration.
	/// </summary>
	/// <remarks>
	///     When set to a non-null value, this configuration will be used instead of the one from the configuration manager.
	///     Set to <c>null</c> to revert to using the default configuration from <see cref="_configManager"/>.
	///     This is useful for temporarily applying different configuration settings without modifying
	///     the configuration manager's state.
	/// </remarks>
	public StretcherConfig? OverrideStretcherConfig { get; set; }
	
	/// <summary>
	///     Gets the current stretcher configuration from the configuration manager.
	///     Can be manually overridden if needed, otherwise always returns the latest configuration.
	/// </summary>
	/// <remarks>
	///     Individual movement calls can pass a per-call configuration via their
	///     <c>config</c> parameter; when that parameter is <c>null</c>, callees fall back
	///     to this property.
	/// </remarks>
	private StretcherConfig StretcherConfig => OverrideStretcherConfig ?? _configManager.StretcherConfig;
	
	/// <summary>
	///		The version of the device firmware. Initially set to "Unknown" until retrieved from
	///		the device. Updated when a version response is received from the device.
	/// </summary>
	public string Version { get; private set; } = "Unknown";
	
	/// <summary>
	///		The number of steps corresponding to 100%.
	/// </summary> 
	public int StepsInHundredPercent { get; private set; }

	/// <summary>
	///     The current motor positions.
	/// </summary>
	public MotorPositions MotorPositions { get; internal set; } = new(2500, 2500, 200);

	/// <summary>
	///     The current clockwise rotation of the stretcher in degree.
	/// </summary>
	/// <remarks>
	///		A rotation of 180 means that movements are flipped.
	/// </remarks>
	public float Rotation { get; set; }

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
        _serialManager.Connect(this, portName, baudRate);
    }

	/// <summary>
	///     Disconnects the stretcher device by closing the serial connection.
	/// </summary>
	public void Disconnect()
	{
		_serialManager.Close();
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
	///     Moves the arms by the specified movement.
	/// </summary>
	/// <param name="movement">A <see cref="Movement" /> struct containing all movement parameters.</param>
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult Move(Movement movement, StretcherConfig? config = null)
    {
	    if (!State.TryBeginMove(out var observedState))
	    {
		    if (observedState is OperationalState.Moving)
		    {
			    ApiLog.Log.Warning("Move rejected: stretcher is already moving .");
			    return MovementResult.Failure([(MovementComponent.Device, ValidationError.StretcherAlreadyInUse)]);
		    }

		    ApiLog.Log.Warning("Move rejected: stretcher is {observedState}, not connected or not initialized.", observedState);
		    return MovementResult.Failure([(MovementComponent.Device, ValidationError.NotConnectedOrNotInitialized)]);
	    }

	    var effectiveConfig = config ?? StretcherConfig;

	    var res = ValidationManager.ValidateMove(MotorPositions, movement, effectiveConfig, State.IsMembraneMounted);
	    res.PlannedMovement = movement;

	    if (res.Status is MovementResultStatus.Failure)
        {
            if (!effectiveConfig.AutoCorrectInvalidMovements)
            {
                State.EndMove();
                return res;
            }

            res = ValidationManager.CorrectMovement(MotorPositions, movement, res, effectiveConfig);
            if (res.Status is MovementResultStatus.FailureDespiteCorrection or MovementResultStatus.CorrectionToNullMovement)
            {
                State.EndMove();
                return res;
            }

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
	///     Moves the arms by specified distances on the X and Y axes with explicit timing.
	/// </summary>
	/// <param name="rightX">
	///		The distance for the right arm to move. For positive values, the arm moves
	///		away from the center.
	/// </param>
	/// <param name="leftX">
	///		The distance for the left arm to move. For positive values, the arm moves
	///		away from the center.
	/// </param>
	/// <param name="y">
	///		The distance to move on the Y-axis. For positive values, both arms move
	///		away from the stretcher.
	/// </param>
	/// <param name="time">The duration for the movement.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement profile,
	///     <c>false</c> for sinusoidal movement profile (default: <c>true</c>).
	/// </param>
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult Move(Distance rightX, Distance leftX, Distance y, Time time, bool isLinearMode = true,
		StretcherConfig? config = null)
	{
		var effectiveConfig = config ?? StretcherConfig;
		var resolvedRightX = rightX.Resolve(StepsInHundredPercent);
		var resolvedLeftX = leftX.Resolve(StepsInHundredPercent);
		var resolvedY = y.Resolve(effectiveConfig.YMax - effectiveConfig.YMin);

		var maxTime = new[]
                {
                    StretcherUtils.GetMaxSpeedTime(resolvedRightX, effectiveConfig),
                    StretcherUtils.GetMaxSpeedTime(resolvedLeftX, effectiveConfig),
                    StretcherUtils.GetMaxSpeedTime(resolvedY, effectiveConfig, isYAxis: true)
                }
                .Select(Math.Abs)
                .Max();
		var minList = new List<int> { Math.Abs(resolvedRightX), Math.Abs(resolvedLeftX), Math.Abs(resolvedY) }
			.Where(m => m != 0)
			.ToList();
		var min = minList.Count != 0 ? minList.Min() : 0;

		return Move(
			new Movement(
				resolvedRightX,
				resolvedLeftX,
				resolvedY,
				time.Resolve(
					maxTime,
					StretcherUtils.GetMinSpeedTime(min, isLinearMode, effectiveConfig), effectiveConfig), isLinearMode
				),
			effectiveConfig
			);
	}

	/// <summary>
	///     Moves the arms by specified X and Y distances.
	///		This method considers the current rotation of the stretcher.
	/// </summary>
	/// <param name="x">
	///		The distance along the x-axis to move.
	///		For Rotation = 0 positive x values move the right arm away from the center and the left arm
	///		towards the center.
	/// </param>
	/// <param name="y">
	///		The distance along the y-axis to move.
	///		For Rotation = 0 positive y values move both arms away from the stretcher.
	/// </param>
	/// <param name="time">The duration for the movement.</param>
	/// <param name="controlMode">
	///     Controls which arm(s) are affected by the movement
	///     (default: <see cref="ControlMode.BothArms"/>).
	/// </param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement profile,
	///     <c>false</c> for sinusoidal movement profile (default: <c>true</c>).
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	public MovementResult Move(Distance x, Distance y, Time time, ControlMode controlMode = ControlMode.BothArms,
		bool isLinearMode = true, StretcherConfig? config = null)
	{
		var effectiveConfig = config ?? StretcherConfig;
		var rawX = x.Resolve(StepsInHundredPercent);
		var rawY = y.Resolve(effectiveConfig.YMax - effectiveConfig.YMin);

		var theta = Rotation * Math.PI / 180.0;

		var cos = Math.Cos(theta);
		var sin = Math.Sin(theta);

		var resolvedX = (int)Math.Round(rawX * cos + rawY * sin);
		var resolvedY = (int)Math.Round(-rawX * sin + rawY * cos);

		return controlMode switch
		{
			ControlMode.LeftArm => Move(
				Distance.FromSteps(0),
				Distance.FromSteps(-resolvedX),
				Distance.FromSteps(resolvedY),
				time,
				isLinearMode,
				effectiveConfig),
			ControlMode.RightArm => Move(
				Distance.FromSteps(resolvedX),
				Distance.FromSteps(0),
				Distance.FromSteps(resolvedY),
				time,
				isLinearMode,
				effectiveConfig),
			ControlMode.BothArms => Move(
				Distance.FromSteps(resolvedX),
				Distance.FromSteps(-resolvedX),
				Distance.FromSteps(resolvedY),
				time,
				isLinearMode,
				effectiveConfig),
			_ => new MovementResult()
		};
	}

	/// <summary>
	///     Sends a command to retrieve the current status of the device.
	/// </summary>
	/// <remarks>
	///     Normally this method should be called with the default value for <paramref name="isHealthCheck"/>.
	///     In this case the status command is sent and causes a timeout if no response is received.
	///     The motor positions from the response will not be used to update the stretcher state, because
	///     the y-axis values are sometimes incorrect, which could cause the stretcher to move into an
	///		end stop during its next movement and require a reinitialization.
	///     <para>
	///         Using <c>false</c> must only be done in the <see cref="OperationalState.Connected"/> state.
	///         The sole intent is to check whether the stretcher is already initialized after connecting,
	///         as the response is used to update the stretcher state to the current position.
	///         After calling this method, wait a short time (e.g. 100 ms) and then check whether the state
	///         has transitioned to <see cref="OperationalState.Initialized"/> and the motor positions have
	///         been updated from their default values. If not, the stretcher is uninitialized and
	///         <see cref="Initialize"/> must be called before any movement commands can be executed.
	///     </para>
	/// </remarks>
	/// <param name="isHealthCheck">
	///     If <c>true</c>, the response is treated as a health check and motor positions are not applied. If the stretcher
	///		is not responsive, a timeout will occur and the state will be set to <see cref="OperationalState.Disconnected"/>.
	///     If <c>false</c>, the response updates the stretcher state and motor positions. See the remarks section.
	/// </param>
	public void GetStatus(bool isHealthCheck = true)
	{
		_serialManager.SendMessage(isHealthCheck ? "s" : "M;L;00000;00000;00000;00002", isHealthCheck);
	}

	/// <summary>
	///		Moves the arms to the left by the specified distance.
	///		This method considers the current rotation of the stretcher.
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
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult MoveLeft(Distance leftX, Time time, ControlMode controlMode = ControlMode.BothArms,
        bool isLinearMode = true, StretcherConfig? config = null)
    {
		return Move(leftX.Invert(), Distance.FromSteps(0), time, controlMode, isLinearMode, config);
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
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult MoveRight(Distance rightX, Time time, ControlMode controlMode = ControlMode.BothArms,
        bool isLinearMode = true, StretcherConfig? config = null)
    {
        return MoveLeft(rightX.Invert(), time, controlMode, isLinearMode, config);
    }

	/// <summary>
	///		Moves the arms forward by the specified distance.
	///		This method considers the current rotation of the stretcher.
	/// </summary>
	/// <param name="y">The distance to move forward.</param>
	/// <param name="time">The duration of the movement.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal (default: <c>true</c>).
	/// </param>
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult MoveForward(Distance y, Time time, bool isLinearMode = true, StretcherConfig? config = null)
    {
        return Move(Distance.FromSteps(0), y.Invert(), time, isLinearMode: isLinearMode, config: config);
    }

	/// <summary>
	///		Moves the arms backward by the specified distance.
	///		This method considers the current rotation of the stretcher.
	/// </summary>
	/// <param name="y">The distance to move backward.</param>
	/// <param name="time">The duration of the movement.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement,
	///     <c>false</c> for sinusoidal (default: <c>true</c>).
	/// </param>
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult MoveBackward(Distance y, Time time, bool isLinearMode = true, StretcherConfig? config = null)
    {
	    return MoveForward(y.Invert(), time, isLinearMode: isLinearMode, config: config);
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
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult Stretch(Distance stretchX, Time time, bool isLinearMode = true, StretcherConfig? config = null)
    {
        var resolvedStretchX = stretchX.Resolve(StepsInHundredPercent) / 2;
        return Move(
	        Distance.FromSteps(resolvedStretchX),
	        Distance.FromSteps(resolvedStretchX),
	        Distance.FromSteps(0),
	        time,
	        isLinearMode,
	        config);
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
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult StretchBalanced(Distance stretchX, Time time, bool isLinearMode = true,
		StretcherConfig? config = null)
    {
        var resolvedStretchX = stretchX.Resolve(StepsInHundredPercent);
        var currentXRatio = GetCurrentXRatio();

        var leftArmStretchX = (int)Math.Round(resolvedStretchX * currentXRatio);
        var rightArmStretchX = resolvedStretchX - leftArmStretchX;

        return Move(
	        Distance.FromSteps(rightArmStretchX),
	        Distance.FromSteps(leftArmStretchX),
	        Distance.FromSteps(0),
	        time,
	        isLinearMode,
	        config);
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
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult Contract(Distance contractX, Time time, bool isLinearMode = true,
		StretcherConfig? config = null)
    {
        return Stretch(contractX.Invert(), time, isLinearMode, config);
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
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult ContractBalanced(Distance contractX, Time time, bool isLinearMode = true,
		StretcherConfig? config = null)
    {
        return StretchBalanced(contractX.Invert(), time, isLinearMode, config);
    }

	/// <summary>
	///     Moves the stretcher to absolute motor positions.
	/// </summary>
	/// <param name="targetPositions">
	///     The target motor positions to move to, specified as a <see cref="MotorPositions"/> object.
	/// </param>
	/// <param name="time">The duration for the movement.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement profile,
	///     <c>false</c> for sinusoidal movement profile (default: <c>true</c>).
	/// </param>
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c> (the default),
	///     the current <see cref="StretcherConfig"/> is used as the base. In either case,
	///     <see cref="StretcherConfig.AllowAsymmetricCompletion"/> and
	///     <see cref="StretcherConfig.AutoCorrectInvalidMovements"/> are forced to support the GoTo semantics.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult GoTo(MotorPositions targetPositions, Time time, bool isLinearMode = true,
		StretcherConfig? config = null)
	{
		var rightXMovement = targetPositions.RightArmX - MotorPositions.RightArmX;
		var leftXMovement = targetPositions.LeftArmX - MotorPositions.LeftArmX;
		var yMovement = targetPositions.Y - MotorPositions.Y;

		var effectiveConfig = (config ?? StretcherConfig) with
		{
			AllowAsymmetricCompletion = true,
			AutoCorrectInvalidMovements = false
		};

		var res = Move(
			Distance.FromSteps(rightXMovement),
			Distance.FromSteps(leftXMovement),
			Distance.FromSteps(yMovement),
			time,
			isLinearMode,
			effectiveConfig);

		CheckForPositionNotReachableError(res);
		return res;
	}

	/// <summary>
	///     Stretches or contracts the arms to reach a target stretch percentage relative to the 100% reference point.
	/// </summary>
	/// <remarks>
	///     <para>
	///         The 100% reference point is set by calling <see cref="SetHundredPercent()"/> or <see cref="SetHundredPercent(int)"/>.
	///     </para>
	/// </remarks>
	/// <param name="stretchPercentage">
	///     The target motor positions to move to, specified as a <see cref="MotorPositions"/> object.
	/// </param>
	/// <param name="time">The duration for the movement.</param>
	/// <param name="isBalanced">Indicating if balanced stretching or contracting should be used.</param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement profile,
	///     <c>false</c> for sinusoidal movement profile (default: <c>true</c>).
	/// </param>
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c>, the current <see cref="StretcherConfig"/>
	///     is used as the base. Asymmetric completion and autocorrection are always enabled for this call.
	/// </param>
	/// <returns>A <see cref="MovementResult" /> indicating the validation status of the movement command.</returns>
	public MovementResult GoTo(float stretchPercentage, Time time, bool isBalanced, bool isLinearMode = true,
		StretcherConfig? config = null)
	{
		var effectiveConfig = (config ?? StretcherConfig) with
		{
			AllowAsymmetricCompletion = true,
			AutoCorrectInvalidMovements = false
		};

		var delta = Distance.FromPercentage(stretchPercentage - GetCurrentStretchPercentage());
		var res = isBalanced
			? StretchBalanced(delta, time, isLinearMode, effectiveConfig)
			: Stretch(delta, time, isLinearMode, effectiveConfig);

		CheckForPositionNotReachableError(res);
		return res;
	}

	/// <summary>
	///     Moves the membrane to an absolute position (point on the membrane) specified as a fraction of the available range.
	/// </summary>
	/// <remarks>
	///     The method internally validates that the target position is reachable within the device's
	///     constraints. If validation fails due to position limits or distance constraints, a result
	///     containing a <see cref="ValidationError.PositionNotReachable"/> error is returned without
	///		executing the movement.
	///     During execution, asymmetric completion and autocorrection are temporarily enabled to allow
	///		the X and Y axes to complete at different times, providing optimal movement control.
	/// </remarks>
	/// <param name="xRatio">
	///     The target horizontal position as a ratio of the available range (0.0 to 1.0).
	///     0.0 = left bracket edge, 1.0 = right bracket edge.
	/// </param>
	/// <param name="yRatio">
	///     The target vertical position as a ratio of the available range (0.0 to 1.0).
	///     0.0 = YMin, 1.0 = YMax.
	/// </param>
	/// <param name="time">
	///     The duration for the movement. Can be specified as absolute milliseconds or as a speed percentage.
	/// </param>
	/// <param name="isLinearMode">
	///     <c>true</c> for linear movement profile,
	///     <c>false</c> for sinusoidal movement profile (default: <c>true</c>).
	/// </param>
	/// <param name="config">
	///     Optional per-call configuration override. When <c>null</c>, the current <see cref="StretcherConfig"/>
	///     is used as the base. Asymmetric completion and autocorrection are always enabled for this call.
	/// </param>
	/// <returns>
	///     A <see cref="MovementResult"/> indicating the validation and execution status of the command.
	///     If successful, contains the executed movement parameters.
	/// </returns>
	public MovementResult GoTo(float xRatio, float yRatio, Time time, bool isLinearMode = true,
		StretcherConfig? config = null)
	{
		var currentXRatio = GetCurrentXRatio();
		var currentYRatio = GetCurrentYRatio();

		// setup validation stretcher with current positions and configuration,
		// enable autocorrection and asymmetric completion to allow successful movement
		// even if the axes complete at different times.
		var serialManager = new SimulationSerialManager();
		var stretcher = new Stretcher(serialManager, _configManager);
		var effectiveConfig = (config ?? StretcherConfig) with
		{
			AllowAsymmetricCompletion = true,
			AutoCorrectInvalidMovements =  false
		};

		serialManager.SetUpForValidation(stretcher, MotorPositions);

		// calculate the required movement for each axis based on the target fractions and current ratios
		var movementLeft = (Math.Clamp(xRatio, 0, 1) - currentXRatio) * 100;
		var movementForward = (currentYRatio - Math.Clamp(yRatio, 0, 1)) * 100;

		// simulate the movements on the validation stretcher
		var res = stretcher.Move(
			Distance.FromSteps(Distance.FromPercentage(-movementLeft)
				.Resolve(GetStretchableSteps())),
			Distance.FromSteps(Distance.FromPercentage(-movementForward)
				.Resolve(StretcherConfig.YMax - StretcherConfig.YMin)),
			time,
			isLinearMode: isLinearMode,
			config: effectiveConfig);

		if (CheckForPositionNotReachableError(res))
			return res;

		// execute the movement on the real stretcher with the validated parameters from the simulation,
		// using the same override config to guarantee successful execution
		return Move(
			Distance.FromSteps(res.ExecutedMovement.RightX),
			Distance.FromSteps(res.ExecutedMovement.LeftX),
			Distance.FromSteps(res.ExecutedMovement.Y),
			time,
			isLinearMode,
			effectiveConfig
		);
	}

	/// <summary>
	///		Checks a movement result for errors indicating that the target position is not reachable due to
	///		position limits or distance constraints. If such errors are found, a
	///		<see cref="ValidationError.PositionNotReachable"/> error is added.
	/// </summary>
	/// <param name="res">The <see cref="MovementResult"/> to be checked.</param>
	/// <returns>
	///		<c>true</c> if an <see cref="ValidationError.PositionNotReachable"/> error is detected,
	///		otherwise <c>false</c>.
	/// </returns>
	private static bool CheckForPositionNotReachableError(MovementResult res)
	{
		if (!res.Errors.Select(e => e.Error).Any(e => e is
			    ValidationError.MinPositionExceeded or
			    ValidationError.MaxPositionExceeded or
			    ValidationError.MinDistanceExceeded))
			return false;

		res.Errors.Add((MovementComponent.BothArms, ValidationError.PositionNotReachable));
		return true;

	}

	/// <summary>
	///     Calculates the current position ratio of the stretcher membrane on both X and Y axes.
	/// </summary>
	/// <remarks>
	///     This method computes normalized position values (0.0 to 1.0) for the membrane's position
	///     relative to the full range of motion on both axes.
	///     <para> X-Axis Ratio Calculation:
	///     The X ratio represents the membrane's horizontal position within the available stretch range.
	///     The membrane bracket on the left side corresponds to a ratio of 0, and the bracket on the
	///     right side corresponds to a ratio of 1. This calculation accounts for the gap between the
	///     arms and the sizes of the membrane brackets on both sides.</para>
	///		<para> Y-Axis Ratio Calculation:
	///     The Y ratio represents the membrane's vertical position within the configured Y-axis limits.
	///     A ratio of 0 corresponds to <see cref="StretcherConfig.YMin"/> (lower limit), and a ratio
	///     of 1 corresponds to <see cref="StretcherConfig.YMax"/> (upper limit).</para>
	/// </remarks>
	/// <returns> A tuple containing:
	///		<list type="bullet">
	///         <item><description><see cref="float"/> xRatio: Normalized horizontal position (0.0 to 1.0)</description></item>
	///         <item><description><see cref="float"/> yRatio: Normalized vertical position (0.0 to 1.0)</description></item>
	///     </list>
	/// </returns>
	public (float xRatio, float yRatio) GetCurrentPositionRatio()
	{
		return (GetCurrentXRatio(), GetCurrentYRatio());
	}
	
	/// <summary>
	///     Calculates the current horizontal position ratio of the membrane within the available stretch range.
	/// </summary>
	/// <remarks>
	///     The ratio accounts for the gap between the arms and the membrane bracket sizes.
	///     A ratio of 0.0 represents the left bracket edge, and 1.0 represents the right bracket edge.
	/// </remarks>
	/// <returns>
	///     A normalized value (0.0 to 1.0) representing the membrane's horizontal position.
	/// </returns>
	private float GetCurrentXRatio()
	{
		var gap = StretcherConfig.GapBetweenArmsRange * StretcherConfig.StepsPerMicrometer;
		var leftBracketSize = StretcherConfig.LeftMembraneBracketSize * StretcherConfig.StepsPerMicrometer;
		var rightBracketSize = StretcherConfig.RightMembraneBracketSize * StretcherConfig.StepsPerMicrometer;
		
		// the ratio at the left bracket of the membrane is 0, at the right bracket 1.
		return (MotorPositions.LeftArmX + gap / 2 - leftBracketSize) 
		       / (MotorPositions.RightArmX + MotorPositions.LeftArmX + gap - leftBracketSize - rightBracketSize);
	}
	
	/// <summary>
	///     Calculates the current vertical position ratio of the membrane within the Y-axis limits.
	/// </summary>
	/// <remarks>
	///     A ratio of 0.0 corresponds to <see cref="StretcherConfig.YMin"/>,
	///		and 1.0 corresponds to <see cref="StretcherConfig.YMax"/>.
	/// </remarks>
	/// <returns>
	///     A normalized value (0.0 to 1.0) representing the membrane's vertical position.
	/// </returns>
	private float GetCurrentYRatio()
	{
		// the ratio at YMin is 0, at YMax is 1.
		return (MotorPositions.Y - StretcherConfig.YMin) / (float)(StretcherConfig.YMax - StretcherConfig.YMin);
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
	///     Handles the parsed response received by the serial port.
	/// </summary>
	/// <param name="responseType">The response type indicator (e.g., v, s, A, R, E).</param>
	/// <param name="newPositions">The parsed motor positions from the response.</param>
	/// <param name="version">The received stretcher version.</param>
	internal void HandleResponse(char responseType, MotorPositions? newPositions, string version)
	{
		switch (responseType)
		{
			case 'v':
				Version = version;
				DataUpdateHandler?.Invoke();
				break;
			case 'A':
			case 'R':
				State.SetInitializedIfConnected();
				if (newPositions is not null)
					MotorPositions = newPositions;
				DataUpdateHandler?.Invoke();
				break;
			case 'E':
				ErrorHandler?.Invoke("The stretcher reported an error and must be re-initialized.");
				State.SetState(OperationalState.Connected);
				break;
		}

		if (responseType is 'R')
			State.EndMove();
	}

	/// <summary>
	///     Calculates and sets the number of steps corresponding to the current arm positions as 100%.
	/// </summary>
	/// <remarks>
	///		This value is used to resolve percentage-based distances to absolute steps in movement commands.
	/// </remarks>
	/// <returns>
	///     The number of steps calculated as the 100% reference point.
	/// </returns>
	public int SetHundredPercent()
	{
		var steps = GetStretchableSteps();
		StepsInHundredPercent = steps;
		return steps;
	}

	/// <summary>
	///		Sets the number of steps corresponding to 100% stretch to a specific value.
	///		This value is then used as the 100 % reference point.
	/// </summary>
	/// <remarks>
	///		This value is used to resolve percentage-based distances to absolute steps in movement commands.
	/// </remarks>
	/// <param name="steps"></param>
	public void SetHundredPercent(int steps)
	{
		StepsInHundredPercent = steps;
	}

	/// <summary>
	///     Calculates the current stretch percentage of the membrane relative to the set 100% reference point.
	/// </summary>
	/// <remarks>
	///     <para>
	///         The 100% reference point is set by calling <see cref="SetHundredPercent()"/> or <see cref="SetHundredPercent(int)"/>.
	///     </para>
	/// </remarks>
	/// <returns>
	///     A float value representing the current stretch as a percentage of the 100% reference point.
	///     For example, 50.0 represents 50% stretch.
	/// </returns>
	public float GetCurrentStretchPercentage()
	{
		return (float)GetStretchableSteps() / StepsInHundredPercent * 100;
	}

	/// <summary>
	///     Calculates the number of steps available for stretching based on current motor positions.
	/// </summary>
	/// <returns>
	///     The number of motor steps representing the current stretchable distance.
	/// </returns>
	public int GetStretchableSteps()
	{
		var gap = StretcherConfig.GapBetweenArmsRange * StretcherConfig.StepsPerMicrometer;
		var leftBracketSize = StretcherConfig.LeftMembraneBracketSize * StretcherConfig.StepsPerMicrometer;
		var rightBracketSize = StretcherConfig.RightMembraneBracketSize * StretcherConfig.StepsPerMicrometer;

		return (int)Math.Round(MotorPositions.RightArmX + MotorPositions.LeftArmX + gap - leftBracketSize - rightBracketSize);
	}

	/// <summary>
	///     Replaces the serial manager used by this stretcher. 
	/// </summary>
	/// <param name="serialManager">The new <see cref="ISerialManager"/> to use.</param>
	public void SetSerialManager(ISerialManager serialManager)
	{
		ApiLog.Log.Information("Setting new serial manager. NewType={NewType}", serialManager.GetType().Name);
		var previous = _serialManager;
		_serialManager = serialManager;

		previous.Close();
		(previous as IDisposable)?.Dispose();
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