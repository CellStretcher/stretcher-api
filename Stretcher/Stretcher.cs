using System.Globalization;
using System.IO.Ports;
using Stretcher.Manager;
using Stretcher.Models;
using Stretcher.Utils;

namespace Stretcher;

/// <summary>
/// The Stretcher class provides methods to control a device via serial communication.
/// It supports movement in multiple directions, initialization, and stretching or contracting operations.
/// </summary>
/// <remarks>
/// This class implements the <see cref="IDisposable"/> interface to ensure proper resource management.
/// </remarks>
/// <param name="serialManager">An instance of <see cref="ISerialManager"/> used for managing serial communication.</param>
/// <param name="errorHandler">A callback <see cref="Action{T}"/> that is invoked when errors occur.</param>
/// <param name="dataUpdateHandler">A callback <see cref="Action"/> that is invoked when data updates occur.</param>
public class Stretcher(ISerialManager serialManager, Action<string>? errorHandler = null, Action? dataUpdateHandler = null) : IDisposable
{
	/// <summary>
	///		An instance of the <see cref="SerialManager"/> class used to manage serial communication with the device.
	/// </summary>
	private readonly ISerialManager _serialManager = serialManager;
	
	/// <summary>
	///		The position of the left arm.
	/// </summary>
	public int LeftArm { get; private set; }
	
	/// <summary>
	///		The position of the right arm.
	/// </summary>
	public int RightArm { get; private set; }
	
	/// <summary>
	///		The position of the Y-axis.
	/// </summary>
	public int YAxis { get; private set; }
	
	/// <summary>
	///		A callback action that is invoked when errors occur.
	/// </summary>
	private readonly Action<string>? _errorHandler = errorHandler;
	
	/// <summary>
	///		A callback action that is invoked when data updates occur.
	/// </summary>
	private readonly Action? _dataUpdateHandler = dataUpdateHandler;
	
	/// <summary>
	/// Connects to the device using the specified port name and baud rate.
	/// </summary>
	/// <param name="portName">The name of the serial port to connect to.</param>
	/// <param name="baudRate">The baud rate for the connection (default is 115200).</param>
	public void Connect(string portName, int baudRate = 115200)
	{
		_serialManager.Connect(portName, HandleResponse, baudRate);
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

	/// <summary>
	/// Handles the response received from the serial port.
	/// </summary>
	/// <param name="sender">The source of the event, typically the serial port.</param>
	/// <param name="e">The event arguments containing data about the received serial data.</param>
	private void HandleResponse(object sender, SerialDataReceivedEventArgs e)	{
		var data = ((SerialPort) sender).ReadTo("\u0003");

		if (string.IsNullOrWhiteSpace(data))
			return;
		
		if (data.StartsWith('\u0002'))
			data = data[1..];

		ApiLog.Log.Debug("Received data from device: {0}", data.Trim());

		switch (data.ElementAt(0))
		{
			case 'v':			
				ApiLog.Log.Information("Device version: {0}", data[1..].Trim());
				_dataUpdateHandler?.Invoke();
				
				break;
			case 'R':
				try
				{
					var motorPositions = data[1..].Trim().Split(';');
					if (motorPositions.Length != 3)
						throw new IOException("Invalid motor positions format.");
					
					LeftArm = int.Parse(motorPositions[0], CultureInfo.InvariantCulture);
					RightArm = int.Parse(motorPositions[1], CultureInfo.InvariantCulture);
					YAxis = int.Parse(motorPositions[2], CultureInfo.InvariantCulture);

					_dataUpdateHandler?.Invoke();
				}
				catch (Exception)
				{
					ApiLog.Log.Fatal("Error parsing motor positions: {0}", data.Trim());
					
					_errorHandler?.Invoke("The stretcher did not update its positions and must be re-initialized.");
				}
				
				break;
			case 'E':
			{
				ApiLog.Log.Fatal("The stretcher reported an error: {0}", data.Trim());
				
				_errorHandler?.Invoke("The stretcher reported an error and must be re-initialized.");
				break;
			}
		}
	}

	void IDisposable.Dispose()
	{
		((IDisposable)_serialManager).Dispose();
		GC.SuppressFinalize(this);
	}
}