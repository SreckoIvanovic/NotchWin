using System.Windows.Threading;
using NotchWin.Services;

namespace NotchWin;

/// <summary>
/// One timer for everything that has to be looked at again and again. Waking up costs a hundred times more than the looking
/// itself, so whatever is due is done together instead of on a timer of its own.
/// </summary>
internal sealed class Rounds
{
    private readonly DispatcherTimer _timer = new();
    private readonly List<Job> _jobs = new();
    private readonly Func<TimeSpan> _clock;

    public Rounds(Func<TimeSpan>? clock = null)
    {
        _clock = clock ?? (() => TimeSpan.FromMilliseconds(Environment.TickCount64));
        _timer.Tick += (_, _) => Go();
    }

    /// <summary>The time from one round to the next. Nothing is done more often than that.</summary>
    public TimeSpan Interval
    {
        get => _timer.Interval;
        set { if (_timer.Interval != value) _timer.Interval = value; } // setting it starts the wait over
    }

    public Job Every(TimeSpan time, Action work)
    {
        var job = new Job(_clock, time, work);
        _jobs.Add(job);
        return job;
    }

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    internal void Go()
    {
        var now = _clock();
        for (int i = 0; i < _jobs.Count; i++) _jobs[i].DoIfDue(now); // a job may add another one
    }

    internal sealed class Job(Func<TimeSpan> clock, TimeSpan time, Action work)
    {
        private TimeSpan _time = time, _next = clock() + time;

        /// <summary>Setting it starts the wait over.</summary>
        public TimeSpan Time
        {
            get => _time;
            set => (_time, _next) = (value, clock() + value);
        }

        public void DoIfDue(TimeSpan now)
        {
            if (now < _next) return;
            // A round that comes a little late doesn't delay all that follow. After a long gap, like sleep, nothing is made up for
            _next = now - _next < _time ? _next + _time : now + _time;
            try { work(); }
            catch (Exception ex) { Log.Error("A regular check failed", ex); } // the others go on
        }
    }
}
