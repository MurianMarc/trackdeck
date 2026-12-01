using System.IO;
using System.Windows;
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
        SizeChanged += (_, e) => Statuses.Tag = e.NewSize.Width < 860 ? 2 : 4;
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
            new { Label = "Total assets", Count = counts.Total, Accent = "#5E97D5", Ink = "#0E1664" },
            new { Label = "Available", Count = counts.Available, Accent = "#5FF2B7", Ink = "#0E1664" },
            new { Label = "Assigned", Count = counts.Assigned, Accent = "#F4DD6B", Ink = "#0E1664" },
            new { Label = "Under maintenance", Count = counts.Repair, Accent = "#F39138", Ink = "#9B4500" }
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
        LocalClock.Text = _clock.LocalTime(_clock.UtcNow).ToString("ddd, dd MMM yyyy  ·  HH:mm:ss");
    }

    private void RefreshActivity() => ShowActivity(_store.RecentActivity());

    private void ShowActivity(AssetStore.ActivityEntry[] activity)
    {
        Activity.ItemsSource = activity;
        NoActivity.Visibility = activity.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
