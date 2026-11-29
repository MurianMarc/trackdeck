#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using TrackDeck;

namespace FigmaExports;

public sealed class Desktop3PrototypeView : UserControl
{
    private enum TransitionKind { Instant, Fade, MoveIn, MoveOut, Push, SlideIn, SlideOut }
    private enum Curve { Linear, In, Out, InOut }
    private sealed record Route(string? Hotspot, int Destination, int Delay, TransitionKind Kind,
        int X, int Y, int Duration, Curve Curve);
    private sealed record Screen(Func<UserControl> Create, Route[] Routes);

    private readonly Screen[] _screens;

    private static Screen[] CreateScreens(AssetStore store, LocalAccount account, TimeProvider clock) =>
    [
        new(static () => new Desktop3View(), new Route[]
        {
            new Route("PrototypeLink1", 1, 0, TransitionKind.Instant, 0, 0, 0, Curve.Linear),
        }),
        new(() => new Desktop4View(account), new Route[]
        {
            new Route("PrototypeLink1", 2, 0, TransitionKind.Instant, 0, 0, 0, Curve.Linear),
        }),
        new(() => new Desktop6View(clock), Array.Empty<Route>()),
        new(() => new AssetWorkspace(store, "Assets"), Array.Empty<Route>()),
        new(() => new AssetWorkspace(store, "Assignment"), Array.Empty<Route>()),
        new(() => new AssetWorkspace(store, "Maintenance"), Array.Empty<Route>()),
    ];

    private readonly Grid _stage = new() { ClipToBounds = true };
    private readonly Stack<int> _history = new();
    private readonly DispatcherTimer _animation = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _delay = new();
    private readonly Stopwatch _clock = new();
    private Grid _current;
    private Grid? _outgoing;
    private Grid? _menuLayer;
    private Button? _menuTrigger;
    private Route? _waiting;
    private Action? _draw;
    private int _index;
    private bool _loaded;

    public Desktop3PrototypeView() : this(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrackDeck", "Beta2"),
        TimeProvider.System)
    {
    }

    internal Desktop3PrototypeView(string dataDirectory, TimeProvider clock)
    {
        var store = new AssetStore(Path.Combine(dataDirectory, "assets.json"));
        var account = new LocalAccount(Path.Combine(dataDirectory, "account.json"));
        _screens = CreateScreens(store, account, clock);
        Width = 1440;
        Height = 1024;
        Content = _stage;
        _current = BuildScreen(0);
        _stage.Children.Add(_current);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || _menuLayer is null) return;
            CloseMenu();
            e.Handled = true;
        };
        _animation.Tick += (_, _) => _draw?.Invoke();
        _delay.Tick += (_, _) =>
        {
            var route = _waiting;
            StopDelay();
            if (route is not null) Follow(route);
        };
        Loaded += (_, _) =>
        {
            _loaded = true;
            ScheduleDelay();
        };
        Unloaded += (_, _) =>
        {
            _loaded = false;
            StopDelay();
            FinishTransition();
            CloseMenu(restoreFocus: false);
        };
    }

    private Grid BuildScreen(int index)
    {
        var screen = _screens[index];
        var view = screen.Create();
        var layer = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            RenderTransform = new TranslateTransform()
        };
        layer.Children.Add(view);
        if (view.FindName("MenuButton") is Button menuButton)
        {
            menuButton.Click += (_, _) =>
            {
                if (ReferenceEquals(layer, _current) && !_animation.IsEnabled) OpenMenu(menuButton);
            };
        }
        foreach (var route in screen.Routes)
        {
            if (route.Hotspot is null) continue;
            var button = view.FindName(route.Hotspot) as Button;
            if (button is not null)
            {
                button.Click += (_, _) =>
                {
                    if (ReferenceEquals(layer, _current)
                        && (view is not Desktop4View login || login.TrySubmit())) Follow(route);
                };
            }
        }
        return layer;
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
        Button[] links = { menu.DashboardButton, menu.AssetsButton, menu.AssignmentsButton, menu.MaintenanceButton };
        menu.Highlight(links[_index - 2]);
        for (var i = 0; i < links.Length; i++)
        {
            var destination = i + 2;
            links[i].Click += (_, _) =>
            {
                CloseMenu(restoreFocus: destination == _index);
                Follow(new Route(null, destination, 0, TransitionKind.Instant, 0, 0, 0, Curve.Linear));
            };
        }

        var backdrop = new Border { Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)) };
        backdrop.MouseLeftButtonDown += (_, _) => CloseMenu();
        menu.CloseButton.Click += (_, _) => CloseMenu();
        _menuTrigger = trigger;
        _menuLayer = new Grid();
        _menuLayer.Children.Add(backdrop);
        _menuLayer.Children.Add(menu);
        _stage.Children.Add(_menuLayer);
        var duration = TimeSpan.FromMilliseconds(300);
        movement.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimationUsingKeyFrames
        {
            KeyFrames =
            {
                new DiscreteDoubleKeyFrame(-575, KeyTime.FromTimeSpan(TimeSpan.Zero)),
                new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(duration), new KeySpline(0, 0, 0.58, 1))
            },
            FillBehavior = FillBehavior.Stop
        });
        backdrop.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration)
        {
            FillBehavior = FillBehavior.Stop
        });
        menu.CloseButton.Focus();
    }

    private void CloseMenu(bool restoreFocus = true)
    {
        if (_menuLayer is null) return;
        _stage.Children.Remove(_menuLayer);
        _menuLayer = null;
        if (restoreFocus) _menuTrigger?.Focus();
        _menuTrigger = null;
    }

    private void StopDelay()
    {
        _delay.Stop();
        _waiting = null;
    }

    private void ScheduleDelay()
    {
        StopDelay();
        if (!_loaded) return;
        foreach (var route in _screens[_index].Routes)
        {
            if (route.Delay <= 0 || (route.Destination < 0 && _history.Count == 0)) continue;
            _waiting = route;
            _delay.Interval = TimeSpan.FromMilliseconds(route.Delay);
            _delay.Start();
            return;
        }
    }

    private void Follow(Route route)
    {
        if (_animation.IsEnabled || (route.Destination < 0 && _history.Count == 0)) return;
        int next = route.Destination < 0 ? _history.Peek() : route.Destination;
        if (next == _index) return;

        var incoming = BuildScreen(next);
        StopDelay();
        if (route.Destination < 0) _history.Pop();
        else _history.Push(_index);
        _index = next;
        var outgoing = _current;
        _outgoing = outgoing;
        _current = incoming;

        if (route.Kind is TransitionKind.MoveOut or TransitionKind.SlideOut) _stage.Children.Insert(0, incoming);
        else _stage.Children.Add(incoming);

        if (route.Duration <= 0 || route.Kind == TransitionKind.Instant)
        {
            FinishTransition();
            return;
        }

        Draw(route, outgoing, incoming, 0);
        _clock.Restart();
        _draw = () =>
        {
            double progress = Math.Min(1, _clock.Elapsed.TotalMilliseconds / route.Duration);
            Draw(route, outgoing, incoming, Ease(route.Curve, progress));
            if (progress >= 1) FinishTransition();
        };
        _animation.Start();
    }

    private void FinishTransition()
    {
        _animation.Stop();
        _clock.Stop();
        _draw = null;
        if (_outgoing is not null) _stage.Children.Remove(_outgoing);
        _outgoing = null;
        _current.Opacity = 1;
        Move(_current, 0, 0);
        ScheduleDelay();
    }

    private void Draw(Route route, Grid outgoing, Grid incoming, double progress)
    {
        double x = Width * route.X;
        double y = Height * route.Y;
        double remaining = 1 - progress;
        switch (route.Kind)
        {
            case TransitionKind.Fade:
                incoming.Opacity = progress;
                break;
            case TransitionKind.SlideIn:
                outgoing.Opacity = remaining;
                Move(incoming, x * remaining, y * remaining);
                break;
            case TransitionKind.SlideOut:
                incoming.Opacity = progress;
                Move(outgoing, x * progress, y * progress);
                break;
            case TransitionKind.MoveIn:
                Move(incoming, x * remaining, y * remaining);
                break;
            case TransitionKind.MoveOut:
                Move(outgoing, x * progress, y * progress);
                break;
            case TransitionKind.Push:
                Move(incoming, x * remaining, y * remaining);
                Move(outgoing, -x * progress, -y * progress);
                break;
        }
    }

    private static void Move(Grid layer, double x, double y)
    {
        if (layer.RenderTransform is TranslateTransform transform)
        {
            transform.X = x;
            transform.Y = y;
        }
    }

    private static double Ease(Curve curve, double value) => curve switch
    {
        Curve.In => value * value,
        Curve.Out => value * (2 - value),
        Curve.InOut => value * value * (3 - 2 * value),
        _ => value
    };
}
