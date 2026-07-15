namespace Medulla.Services;

public sealed class SingleInstanceCoordinator : IDisposable
{
    private const string MutexName = "Local\\Cerebrum.Medulla.Singleton";
    private const string ActivationEventName = "Local\\Cerebrum.Medulla.Activate";
    private readonly Mutex _mutex = new(initiallyOwned: false, MutexName);
    private readonly EventWaitHandle _activationEvent = new(false, EventResetMode.AutoReset, ActivationEventName);
    private readonly EventWaitHandle _stopEvent = new(false, EventResetMode.ManualReset);
    private readonly ManualResetEventSlim _ready = new(false);
    private readonly Thread _lifetimeThread;
    private readonly Action _activationRequested;
    private bool _disposed;

    public SingleInstanceCoordinator(Action activationRequested)
    {
        _activationRequested = activationRequested ?? throw new ArgumentNullException(nameof(activationRequested));
        _lifetimeThread = new Thread(RunLifetime)
        {
            IsBackground = true,
            Name = "Medulla single-instance owner"
        };
        _lifetimeThread.Start();
        _ready.Wait();
        if (!IsPrimary)
        {
            _ = _activationEvent.Set();
        }
    }

    public bool IsPrimary { get; private set; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _ = _stopEvent.Set();
        _ = _lifetimeThread.Join(TimeSpan.FromSeconds(1));
        _ready.Dispose();
        _stopEvent.Dispose();
        _activationEvent.Dispose();
        _mutex.Dispose();
        GC.SuppressFinalize(this);
    }

    private void RunLifetime()
    {
        var ownsMutex = false;
        try
        {
            try
            {
                ownsMutex = _mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                ownsMutex = true;
            }

            IsPrimary = ownsMutex;
            _ready.Set();
            if (!ownsMutex)
            {
                return;
            }

            var handles = new WaitHandle[] { _activationEvent, _stopEvent };
            while (WaitHandle.WaitAny(handles) == 0)
            {
                try
                {
                    _activationRequested();
                }
                catch (Exception)
                {
                }
            }
        }
        finally
        {
            if (!_ready.IsSet)
            {
                _ready.Set();
            }

            if (ownsMutex)
            {
                _mutex.ReleaseMutex();
            }
        }
    }
}
