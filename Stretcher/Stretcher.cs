using Stretcher.Manager;
using Stretcher.Models;

namespace Stretcher;

/// <summary>
/// The Stretcher class provides methods to control a device via serial communication.
/// It supports movement in multiple directions, initialization, and stretching or contracting operations.
/// </summary>
/// <remarks>
/// This class implements the <see cref="IDisposable"/> interface to ensure proper resource management.
/// </remarks>
/// <param name="serialManager">An instance of <see cref="ISerialManager"/> used for managing serial communication.</param>
public class Stretcher(ISerialManager serialManager) : IDisposable
{
	/// <summary>
	/// An instance of the <see cref="SerialManager"/> class used to manage serial communication with the device.
	/// </summary>
	private readonly ISerialManager _serialManager = serialManager;
	
	/// <summary>
	/// Connects to the device using the specified port name and baud rate.
	/// </summary>
	/// <param name="portName">The name of the serial port to connect to.</param>
	/// <param name="baudRate">The baud rate for the connection (default is 115200).</param>
	public void Connect(string portName, int baudRate = 115200)
	{
		_serialManager.Connect(portName, baudRate);
	}
	
	/// <summary>
	/// Sends a command to retrieve the version of the device.
	/// </summary>
	public void GetVersion()
	{
		_serialManager.SendMessage("v");
	}
	
	/// <summary>
	/// Sends a command to initialize the device.
	/// </summary>
	public void Initialize()
	{
		_serialManager.SendMessage("I");
	}
	
	/// <summary>
	/// Formats an integer value as a signed 5-digit string.
	/// </summary>
	/// <param name="value">The integer value to format.</param>
	/// <returns>A signed 5-digit string representation of the value.</returns>
	private static string FormatSigned(int value)
	{
		return value < 0 ? $"-{Math.Abs(value):00000}" : $"{value:00000}";
	}
	
	/// <summary>
	/// Sends a movement command to the device.
	/// </summary>
	/// <param name="leftX">The number of movement steps for the left arm.</param>
	/// <param name="rightX">The number of movement steps for the right arm.</param>
	/// <param name="z">The movement steps for the second axis.</param>
	/// <param name="time">The duration of the movement in milliseconds.</param>
	/// <param name="isLinearMode">Specifies whether the movement is linear (true) or sinusoidal (false),
	/// default is true.</param>
	public void SendMove(int leftX, int rightX, int z, int time, bool isLinearMode = true)
	{
		var moveMode = isLinearMode ? "L" : "S";
		var msg = $"M;{moveMode};{FormatSigned(rightX)};{FormatSigned(leftX)};{FormatSigned(z)};{time:00000}";
		_serialManager.SendMessage(msg);
	}
	
	/// <summary>Moves the arms to the left by the specified number of steps.</summary>
	/// <param name="leftX">Number of movement steps to the left (positive values).</param>
	/// <param name="time">Movement duration in milliseconds.</param>
	/// <param name="controlMode">Arm(s) affected by the movement
	/// (default: <see cref="ControlMode.BothArms"/>).</param>
	/// <param name="isLinearMode"><c>true</c> for linear movement,
	/// <c>false</c> for sinusoidal (default: <c>true</c>).</param>
	public void MoveLeft(int leftX, int time, ControlMode controlMode = ControlMode.BothArms, bool isLinearMode = true)
	{
		switch (controlMode)
		{
			case ControlMode.LeftArm:
				SendMove(0, leftX, 0, time, isLinearMode);
				break;
			case ControlMode.RightArm:
				SendMove(-leftX, 0, 0, time, isLinearMode);
				break;
			case ControlMode.BothArms:
				SendMove(-leftX, leftX, 0, time, isLinearMode);
				break;
		}
	}
	
	/// <summary>Moves the arms to the right by the specified number of steps.</summary>
	/// <param name="rightX">Number of movement steps to the right (positive values).</param>
	/// <param name="time">Movement duration in milliseconds.</param>
	/// <param name="controlMode">Arm(s) affected by the movement
	/// (default: <see cref="ControlMode.BothArms"/>).</param>
	/// <param name="isLinearMode"><c>true</c> for linear movement,
	/// <c>false</c> for sinusoidal (default: <c>true</c>).</param>
	public void MoveRight(int rightX, int time, ControlMode controlMode = ControlMode.BothArms, bool isLinearMode = true)
	{
		MoveLeft(-rightX, time, controlMode, isLinearMode);
	}
	
	/// <summary>Moves the arms forward by the specified amount.</summary>
	/// <param name="z">Number of movement steps forward (positive values).</param>
	/// <param name="time">Movement duration in milliseconds.</param>
	/// <param name="isLinearMode"><c>true</c> for linear movement,
	/// <c>false</c> for sinusoidal (default: <c>true</c>).</param>
	public void MoveForward(int z, int time, bool isLinearMode = true)
	{
		SendMove(0, 0, -z, time, isLinearMode);
	}
	
	/// <summary>Moves the arms backward by the specified amount.</summary>
	/// <param name="z">Number of movement steps backward (positive values).</param>
	/// <param name="time">Movement duration in milliseconds.</param>
	/// <param name="isLinearMode"><c>true</c> for linear movement,
	/// <c>false</c> for sinusoidal (default: <c>true</c>).</param>
	public void MoveBackward(int z, int time, bool isLinearMode = true)
	{
		SendMove(0, 0, z, time, isLinearMode);
	}
	
	/// <summary>
	/// Stretches the arms outward symmetrically.
	/// </summary>
	/// <param name="stretchX">The number of steps for each arm.</param>
	/// <param name="time">The duration of the stretch in milliseconds.</param>
	/// <param name="isLinearMode"><c>true</c> for linear movement,
	/// <c>false</c> for sinusoidal (default: <c>true</c>).</param>
	public void Stretch(int stretchX, int time, bool isLinearMode = true)
	{
		SendMove(stretchX, stretchX, 0, time, isLinearMode);
	}
	
	/// <summary>
	/// Contracts the arms inward symmetrically.
	/// </summary>
	/// <param name="contractX">The number of steps for each arm.</param>
	/// <param name="time">The duration of the contract in milliseconds.</param>
	/// <param name="isLinearMode"><c>true</c> for linear movement,
	/// <c>false</c> for sinusoidal (default: <c>true</c>).</param>
	public void Contract(int contractX, int time, bool isLinearMode = true)
	{
		SendMove(-contractX, -contractX, 0, time, isLinearMode);
	}
	
	/// <summary>
	/// Sends a command to stop any ongoing movement of the device.
	/// After usage, the stretcher must be re-initialized.
	/// </summary>
	public void Stop()
	{
		_serialManager.SendMessage("H");
	}

	void IDisposable.Dispose()
	{
		((IDisposable)_serialManager).Dispose();
		GC.SuppressFinalize(this);
	}
}