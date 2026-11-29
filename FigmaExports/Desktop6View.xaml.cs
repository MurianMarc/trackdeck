using System.Windows.Controls;
using System.Windows.Threading;
using TrackDeck;

namespace FigmaExports;

public partial class Desktop6View : UserControl
{
    private readonly TrackDeckClock _clock;
    private readonly AssetStore _store;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    internal Desktop6View(TrackDeckClock clock, AssetStore store)
    {
        _clock = clock;
        _store = store;
        InitializeComponent();
        var counts = store.Counts();
        Statuses.ItemsSource = new[]
        {
            new { Label = "Total assets", Count = counts.Total, Color = "#5E97D5" },
            new { Label = "Available", Count = counts.Available, Color = "#5FF2B7" },
            new { Label = "Assigned", Count = counts.Assigned, Color = "#F4DD6B" },
            new { Label = "Under maintenance", Count = counts.Repair, Color = "#E591B7" }
        };
        RefreshActivity();
        RefreshClock();
        _timer.Tick += (_, _) => RefreshClock();
        Loaded += (_, _) => { RefreshClock(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    internal void RefreshClock()
    {
        var (utc, source) = _clock.Read();
        LocalClock.Text = (source == "Internet UTC" ? utc.ToUniversalTime() : _clock.LocalTime(utc))
            .ToString("ddd, dd MMM yyyy  ·  HH:mm:ss");
        ClockSource.Text = source;
    }

    internal void RefreshActivity()
    {
        var activity = _store.RecentActivity();
        Activity.ItemsSource = activity.Length == 0 ? ["No activity yet."] : activity;
    }
}
