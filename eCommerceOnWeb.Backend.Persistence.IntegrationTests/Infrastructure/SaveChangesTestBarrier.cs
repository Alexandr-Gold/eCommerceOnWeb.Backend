namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;

internal sealed class SaveChangesTestBarrier
{
    private readonly object _sync = new();

    private BarrierState? _state;
    private int _arrivals;
    private TaskCompletionSource _firstArrivalTcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task WaitForFirstArrivalAsync() => _firstArrivalTcs.Task;

    public void Arm(
        int participantCount,
        TimeSpan? timeout = null)
    {
        if (participantCount < 2)
            throw new ArgumentOutOfRangeException(nameof(participantCount));

        lock (_sync)
        {
            if (_state is not null)
                throw new InvalidOperationException("Barrier is already armed.");

            _arrivals = 0;
            _firstArrivalTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

            _state = new BarrierState(
                participantCount,
                timeout ?? TimeSpan.FromSeconds(20));
        }
    }

    public async Task SignalAndWaitAsync(
        CancellationToken cancellationToken = default)
    {
        BarrierState? state;

        lock (_sync)
        {
            state = _state;
            if (state is null) return;

            _arrivals++;

            if (_arrivals > state.ParticipantCount)
                throw new InvalidOperationException(
                    "Unexpected number of barrier participants.");

            if (_arrivals == 1)
                _firstArrivalTcs.TrySetResult();   // ← сигнал «первый участник дошёл»

            if (_arrivals == state.ParticipantCount)
                state.Signal.TrySetResult(true);
        }

        await state.Signal.Task.WaitAsync(
            state.Timeout,
            cancellationToken);
    }

    public void Disarm()
    {
        lock (_sync)
        {
            _state = null;
            _arrivals = 0;

            // Canceled, а не Result: если кто-то ждёт firstArrival после Disarm,
            // получит TaskCanceledException («barrier disarmed, handler не дошёл»),
            // а не ложный «успех». На уже завершённой TCS — no-op.
            _firstArrivalTcs.TrySetCanceled();
        }
    }

    private sealed class BarrierState
    {
        public int ParticipantCount { get; }
        public TimeSpan Timeout { get; }
        public TaskCompletionSource<bool> Signal { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public BarrierState(int participantCount, TimeSpan timeout)
        {
            ParticipantCount = participantCount;
            Timeout = timeout;
        }
    }
}
