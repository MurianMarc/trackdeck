using System.Windows.Controls;
using System.Windows.Threading;

namespace FigmaExports;

public partial class Desktop6View : UserControl
{
    private readonly TimeProvider _clock;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    internal Desktop6View(TimeProvider clock)
    {
        _clock = clock;
        InitializeComponent();
        RefreshClock();
        _timer.Tick += (_, _) => RefreshClock();
        Loaded += (_, _) => { RefreshClock(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    internal void RefreshClock()
    {
        LocalClock.Text = _clock.GetLocalNow().ToString("ddd, dd MMM yyyy  ·  HH:mm:ss");
    }
}
