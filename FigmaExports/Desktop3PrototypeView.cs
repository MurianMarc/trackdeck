using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Data.Sqlite;
using TrackDeck;

namespace FigmaExports;

public sealed class Desktop3PrototypeView : UserControl
{
    private readonly AssetStore _store;
    private readonly LocalAccount _account;
    private readonly TrackDeckClock _clock;
    private readonly Grid _stage = new() { ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(0, 53, 102)) };
    private Grid? _menuLayer;
    private bool _menuClosing;
    private Button? _menuTrigger;
    private CancellationTokenSource? _sync;
    private UserControl? _current;
    private int _index;

    public Desktop3PrototypeView() : this(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrackDeck", "Beta3"),
        TimeProvider.System,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrackDeck", "Beta2"))
    {
    }

    internal Desktop3PrototypeView(string dataDirectory, TimeProvider time, string? legacyDirectory = null)
    {
        _clock = new TrackDeckClock(time);
        _store = new AssetStore(dataDirectory, _clock, legacyDirectory);
        _account = new LocalAccount(_store);
        Width = 1440;
        Height = 1024;
        Content = _stage;
        Navigate(0);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || _menuLayer is null) return;
            CloseMenu();
            e.Handled = true;
        };
        Loaded += (_, _) =>
        {
            if (_sync is not null) return;
            _sync = new CancellationTokenSource();
            _ = SynchronizeAsync(_sync.Token);
        };
        Unloaded += (_, _) =>
        {
            _sync?.Cancel();
            _sync?.Dispose();
            _sync = null;
            CloseMenu(restoreFocus: false, animate: false);
        };
    }

    private async Task SynchronizeAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        try
        {
            do
            {
                if (await _clock.SynchronizeAsync(token) && !token.IsCancellationRequested)
                {
                    // Clock synchronization need not initialize storage ahead of sign-in.
                    if (_index >= 2)
                    {
                        try
                        {
                            _store.LogTime("clock_synchronized");
                        }
                        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
                        {
                            System.Diagnostics.Trace.TraceWarning("Could not save a clock synchronization event.");
                        }
                    }
                    if (_current is Desktop6View dashboard) dashboard.RefreshClock();
                }
            } while (await timer.WaitForNextTickAsync(token));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private void Navigate(int destination, bool animate = true)
    {
        if (_current is not null && destination == _index) return;
        UserControl view;
        try
        {
            view = destination switch
            {
                0 => new Desktop3View(),
                1 => new Desktop4View(_account),
                2 => new Desktop6View(_clock, _store),
                3 => new AssetWorkspace(_store, "Assets"),
                4 => new AssetWorkspace(_store, "Assignment"),
                5 => new AssetWorkspace(_store, "Maintenance"),
                6 => new UsersView(_store),
                _ => throw new ArgumentOutOfRangeException(nameof(destination))
            };
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            MessageBox.Show("TrackDeck could not open its local database or import the saved JSON. The original JSON is still available.",
                "TrackDeck", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var previous = _current;
        _index = destination;
        _current = view;
        _stage.Children.Clear();
        animate = animate && previous is not null && IsLoaded && SystemParameters.ClientAreaAnimation;
        if (animate)
        {
            previous!.IsHitTestVisible = false;
            _stage.Children.Add(previous);
        }
        _stage.Children.Add(view);
        if (animate)
        {
            var offset = new TranslateTransform();
            view.RenderTransform = offset;
            var fade = Motion.Ease(0, 1, 190);
            fade.Completed += (_, _) =>
            {
                if (!ReferenceEquals(previous, _current)) _stage.Children.Remove(previous);
            };
            view.BeginAnimation(OpacityProperty, fade);
            offset.BeginAnimation(TranslateTransform.XProperty, Motion.Ease(10, 0, 190));
        }

        if (view.FindName("PrototypeLink1") is Button loginButton)
            loginButton.Click += (_, _) =>
            {
                if (ReferenceEquals(view, _current) && (view is not Desktop4View login || login.TrySubmit()))
                    Navigate(destination + 1);
            };
        if (view.FindName("SignUpButton") is Button signUp)
            signUp.Click += (_, _) => { if (ReferenceEquals(view, _current)) Navigate(1); };
        if (view.FindName("MenuButton") is Button menuButton)
            menuButton.Click += (_, _) =>
            {
                if (ReferenceEquals(view, _current)) OpenMenu(menuButton);
            };
    }

    private void OpenMenu(Button trigger)
    {
        if (_menuLayer is not null) return;

        var movement = new TranslateTransform();
        var menu = new Frame8View
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            RenderTransform = movement
        };
        Button[] links = { menu.DashboardButton, menu.AssetsButton, menu.AssignmentsButton, menu.MaintenanceButton, menu.UsersButton };
        menu.Highlight(links[_index - 2]);
        for (var i = 0; i < links.Length; i++)
        {
            var destination = i + 2;
            links[i].Click += (_, _) =>
            {
                if (_menuClosing) return;
                CloseMenu(restoreFocus: destination == _index, animate: destination == _index);
                Navigate(destination);
            };
        }

        var backdrop = new Border { Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)) };
        backdrop.MouseLeftButtonDown += (_, _) => CloseMenu();
        menu.CloseButton.Click += (_, _) => CloseMenu();
        menu.LogoutButton.Click += (_, _) =>
        {
            if (_menuClosing) return;
            CloseMenu(restoreFocus: false, animate: false);
            Navigate(0, animate: false);
            if (_current?.FindName("PrototypeLink1") is Button login) login.Focus();
        };
        _menuTrigger = trigger;
        _menuLayer = new Grid();
        _menuLayer.Children.Add(backdrop);
        _menuLayer.Children.Add(menu);
        _stage.Children.Add(_menuLayer);
        if (!SystemParameters.ClientAreaAnimation)
        {
            menu.CloseButton.Focus();
            return;
        }
        movement.BeginAnimation(TranslateTransform.XProperty, Motion.Ease(-menu.Width, 0, 220));
        backdrop.BeginAnimation(OpacityProperty, Motion.Ease(0, 1, 220));
        menu.CloseButton.Focus();
    }

    private void CloseMenu(bool restoreFocus = true, bool animate = true)
    {
        if (_menuLayer is not { } layer || (_menuClosing && animate)) return;
        if (restoreFocus) _menuTrigger?.Focus();

        if (animate && IsLoaded && SystemParameters.ClientAreaAnimation
            && layer.Children[1] is Frame8View menu && menu.RenderTransform is TranslateTransform movement)
        {
            _menuClosing = true;
            layer.IsHitTestVisible = false;
            var close = Motion.Ease(movement.X, -menu.Width, 150);
            close.Completed += (_, _) => RemoveMenu();
            movement.BeginAnimation(TranslateTransform.XProperty, close);
            var backdrop = layer.Children[0];
            backdrop.BeginAnimation(OpacityProperty, Motion.Ease(backdrop.Opacity, 0, 150));
            return;
        }

        RemoveMenu();

        void RemoveMenu()
        {
            if (!ReferenceEquals(_menuLayer, layer)) return;
            _stage.Children.Remove(layer);
            _menuLayer = null;
            _menuTrigger = null;
            _menuClosing = false;
        }
    }
}
