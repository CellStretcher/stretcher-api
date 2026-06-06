namespace Stretcher.Models;

/// <summary>
///		Represents the current state of the stretcher device,
///		including its operational state and whether the membrane is mounted.
/// </summary>
/// <param name="IsConnected">
///		A function that returns the connection status of the serial manager currently in use.
/// </param>
public record StretcherState(Func<bool> IsConnected)
{
	/// <summary>
	///		The backing field for <see cref="OperationalState"/>.
	/// </summary>
	private OperationalState _operationalState = OperationalState.Disconnected;

	/// <summary>
	///     Synchronizes all reads and writes of <see cref="_operationalState"/>.
	/// </summary>
	private readonly object _lock = new();

	/// <summary>
	///     The current <see cref="OperationalState"/> of the stretcher device.
	///     Reading this property reconciles the stored state with the current
	///     connection status reported by <see cref="IsConnected"/>.
	/// </summary>
	public OperationalState OperationalState
	{
		get
		{
			lock (_lock)
			{
				return ReconcileWithConnection();
			}
		}
	}

	/// <summary>
	///		Indicates whether the membrane is currently mounted or not.
	/// </summary>
	public bool IsMembraneMounted { get; set; }

	/// <summary>
	///     Atomically transitions the state to <see cref="OperationalState.Moving"/>
	///     if a new movement is currently permitted.
	/// </summary>
	/// <param name="currentState">
	///     Receives the state observed at the time of the check, regardless of whether
	///     the transition succeeded. Callers can use this to distinguish rejection reasons
	///     (e.g. already moving vs. not initialized) without a separate read.
	/// </param>
	/// <returns><c>true</c> when the transition succeeded, <c>false</c> otherwise.</returns>
	internal bool TryBeginMove(out OperationalState currentState)
	{
		lock (_lock)
		{
			currentState = ReconcileWithConnection();
			if (currentState is OperationalState.Moving)
				return false;
			if (currentState < OperationalState.Initialized)
				return false;

			_operationalState = OperationalState.Moving;
			return true;
		}
	}

	/// <summary>
	///     Atomically transitions from <see cref="OperationalState.Moving"/> back to
	///     <see cref="OperationalState.Initialized"/>. No-op when not currently moving.
	/// </summary>
	internal void EndMove()
	{
		lock (_lock)
		{
			if (ReconcileWithConnection() is OperationalState.Moving)
				_operationalState = OperationalState.Initialized;
		}
	}

	/// <summary>
	///     Atomically transitions from <see cref="OperationalState.Connected"/> to
	///     <see cref="OperationalState.Initialized"/>. No-op in any other state.
	/// </summary>
	internal void SetInitializedIfConnected()
	{
		lock (_lock)
		{
			if (ReconcileWithConnection() is OperationalState.Connected)
				_operationalState = OperationalState.Initialized;
		}
	}

	/// <summary>
	///     Sets the state to <paramref name="state"/>.
	/// </summary>
	/// <param name="state">The value the state is set to.</param>
	internal void SetState(OperationalState state)
	{
		lock (_lock)
		{
			_operationalState = state;
		}
	}

	/// <summary>
	///     Reconciles the stored state with the current connection status reported by
	///     <see cref="IsConnected"/>. Must be called while holding <see cref="_lock"/>.
	/// </summary>
	private OperationalState ReconcileWithConnection()
	{
		var isConnected = IsConnected();

		if (isConnected && _operationalState is OperationalState.Disconnected)
			_operationalState = OperationalState.Connected;

		if (!isConnected)
			_operationalState = OperationalState.Disconnected;

		return _operationalState;
	}
}
