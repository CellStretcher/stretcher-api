using Stretcher.Manager;

namespace Stretcher.Models;

/// <summary>
///		Represents the current state of the stretcher device,
///		including its operational state and whether the membrane is mounted.
/// </summary>
public record StretcherState(ISerialManager SerialManager)
{
	/// <summary>
	///		The backing field for <see cref="OperationalState"/>. 
	/// </summary>
	private OperationalState _operationalState = OperationalState.Disconnected;

	/// <summary>
	///     The current <see cref="OperationalState"/> of the stretcher device.
	/// </summary>
	public OperationalState OperationalState {
		get
		{
			if (SerialManager.IsConnected && _operationalState is OperationalState.Disconnected)
				_operationalState = OperationalState.Connected;

			if (SerialManager.IsConnected)
				return _operationalState;

			_operationalState = OperationalState.Disconnected;
			return OperationalState.Disconnected;
		}
		internal set => _operationalState = value;
	}

	/// <summary>
	///		Indicates whether the membrane is currently mounted or not.
	/// </summary>
	public bool IsMembraneMounted { get; set; }
}