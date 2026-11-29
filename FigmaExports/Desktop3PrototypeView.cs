#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace FigmaExports;

public sealed class Desktop3PrototypeView : UserControl
{
    private enum TransitionKind { Instant, Fade, MoveIn, MoveOut, Push, SlideIn, SlideOut }
    private enum Curve { Linear, In, Out, InOut }
    private sealed record Route(string? Hotspot, int Destination, int Delay, TransitionKind Kind,
        int X, int Y, int Duration, Curve Curve);
    private sealed record Screen(Func<UserControl> Create, Route[] Routes);

    private readonly Screen[] _screens =
    {
        new(static () => new Desktop3View(), new Route[]
        {
            new Route("PrototypeLink1", 1, 0, TransitionKind.Instant, 0, 0, 0, Curve.Linear),
            new Route("PrototypeLink2", 1, 0, TransitionKind.Instant, 0, 0, 0, Curve.Linear),
        }),
        new(static () => new Desktop4View(), new Route[]
        {
            new Route("PrototypeLink1", 2, 0, TransitionKind.Instant, 0, 0, 0, Curve.Linear),
        }),
        new(static () => new Desktop6View(), new Route[]
        {

        }),
    };

    private readonly Grid _stage = new() { ClipToBounds = true };
    private readonly Stack<int> _history = new();
    private readonly DispatcherTimer _animation = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _delay = new();
    private readonly Stopwatch _clock = new();
    private Grid _current;
    private Grid? _outgoing;
    private Route? _waiting;
    private Action? _draw;
    private int _index;
    private bool _loaded;

    public Desktop3PrototypeView()
    {
        Width = 1440;
        Height = 1024;
        Content = _stage;
        _current = BuildScreen(0);
        _stage.Children.Add(_current);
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
        foreach (var route in screen.Routes)
        {
            if (route.Hotspot is null) continue;
            var button = view.FindName(route.Hotspot) as Button;
            if (button is not null)
            {
                button.Click += (_, _) =>
                {
                    if (ReferenceEquals(layer, _current)) Follow(route);
                };
            }
        }
        return layer;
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
