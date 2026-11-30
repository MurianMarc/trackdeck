using System.IO;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using TrackDeck;

namespace FigmaExports;

public partial class Desktop6View : UserControl
{
    private readonly TrackDeckClock _clock;
    private readonly AssetStore _store;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _ticks;
    private bool _refreshing;

    internal Desktop6View(TrackDeckClock clock, AssetStore store)
    {
        _clock = clock;
        _store = store;
        InitializeComponent();
        ShowCounts(store.Counts());
        RefreshActivity();
        RefreshClock();
        _timer.Tick += async (_, _) =>
        {
            RefreshClock();
            if (++_ticks % 5 == 0) await RefreshDashboardAsync();
        };
        Loaded += (_, _) => { RefreshClock(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void ShowCounts((long Total, long Available, long Assigned, long Repair) counts)
    {
        Statuses.ItemsSource = new[]
        {
            new { Label = "Total assets", Count = counts.Total, Color = "#5E97D5" },
            new { Label = "Available", Count = counts.Available, Color = "#5FF2B7" },
            new { Label = "Assigned", Count = counts.Assigned, Color = "#F4DD6B" },
            new { Label = "Under maintenance", Count = counts.Repair, Color = "#E591B7" }
        };
    }

    private async Task RefreshDashboardAsync()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            var (counts, activity) = await Task.Run(() => (_store.Counts(), _store.RecentActivity()));
            if (!IsLoaded) return;
            ShowCounts(counts);
            ShowActivity(activity);
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("Could not refresh the dashboard.");
        }
        finally
        {
            _refreshing = false;
        }
    }

    internal void RefreshClock()
    {
        var (utc, source) = _clock.Read();
        LocalClock.Text = (source == "Internet UTC" ? utc.ToUniversalTime() : _clock.LocalTime(utc))
            .ToString("ddd, dd MMM yyyy  ·  HH:mm:ss");
        ClockSource.Text = source == "Windows" ? "Windows · local time" : source;
    }

    private void RefreshActivity() => ShowActivity(_store.RecentActivity());

    private void ShowActivity(string[] activity) =>
        Activity.ItemsSource = activity.Length == 0 ? ["No activity yet."] : activity;
}
