using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace LumenPlayer.App.Infrastructure;

/// <summary>
/// Globalny hook myszy. WPF nie otrzymuje zdarzeń myszy nad oknem HwndHost
/// (mpv przejmuje okno potomne), dlatego gesty nad obrazem obsługujemy tutaj.
/// Hook nie blokuje zdarzeń — zawsze przekazuje je dalej.
/// </summary>
public sealed class VideoMouseHook : IDisposable
{
    private readonly NativeMethods.LowLevelMouseProc _procedure;
    private readonly Func<Rect?> _videoBoundsProvider;
    private readonly Func<bool> _isActive;
    private readonly DispatcherTimer _singleClickTimer;
    private IntPtr _hook;
    private bool _disposed;

    private bool _leftDown;
    private bool _dragged;
    private Point _downPoint;
    private Point _lastPoint;
    private DateTime _lastLeftUp = DateTime.MinValue;
    private Point _lastLeftUpPoint;
    private Point? _pendingClick;

    public VideoMouseHook(Func<Rect?> videoBoundsProvider, Func<bool> isActive)
    {
        _videoBoundsProvider = videoBoundsProvider;
        _isActive = isActive;
        _procedure = HookCallback;
        _singleClickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
        _singleClickTimer.Tick += (_, _) =>
        {
            _singleClickTimer.Stop();
            if (_pendingClick is { } point)
            {
                _pendingClick = null;
                LeftClick?.Invoke(this, point);
            }
        };
    }

    public event EventHandler<Point>? LeftClick;
    public event EventHandler<Point>? DoubleClick;
    public event EventHandler<Point>? RightClick;
    public event EventHandler<Point>? MiddleClick;
    public event EventHandler<VideoMouseWheelEventArgs>? Wheel;
    public event EventHandler<Point>? DragStart;
    public event EventHandler<PanEventArgs>? DragMove;
    public event EventHandler? DragEnd;
    public event EventHandler<Point>? MouseMoved;

    public bool IsInstalled => _hook != IntPtr.Zero;

    public void Install()
    {
        if (_hook != IntPtr.Zero)
        {
            return;
        }

        var module = NativeMethods.GetModuleHandle(null);
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _procedure, module, 0);
        if (_hook == IntPtr.Zero)
        {
            Debug.WriteLine($"Nie udało się zainstalować hooka myszy (błąd {Marshal.GetLastWin32Error()}).");
        }
    }

    public void Uninstall()
    {
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        _singleClickTimer.Stop();
        _pendingClick = null;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_disposed)
        {
            try
            {
                HandleMessage(wParam, lParam);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void HandleMessage(IntPtr wParam, IntPtr lParam)
    {
        if (!_isActive())
        {
            return;
        }

        var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
        var screenPoint = new Point(data.pt.X, data.pt.Y);
        var bounds = _videoBoundsProvider();
        var overVideo = bounds is { } rect && rect.Contains(screenPoint);

        switch ((int)wParam)
        {
            case NativeMethods.WM_MOUSEMOVE:
                MouseMoved?.Invoke(this, screenPoint);
                if (_leftDown && overVideo)
                {
                    var deltaX = screenPoint.X - _lastPoint.X;
                    var deltaY = screenPoint.Y - _lastPoint.Y;
                    if (_dragged || Math.Abs(screenPoint.X - _downPoint.X) > 3 || Math.Abs(screenPoint.Y - _downPoint.Y) > 3)
                    {
                        if (!_dragged)
                        {
                            _dragged = true;
                            DragStart?.Invoke(this, _downPoint);
                        }

                        DragMove?.Invoke(this, new PanEventArgs(deltaX, deltaY, _downPoint, screenPoint));
                    }
                }

                _lastPoint = screenPoint;
                break;

            case NativeMethods.WM_LBUTTONDOWN:
                if (overVideo)
                {
                    _leftDown = true;
                    _dragged = false;
                    _downPoint = screenPoint;
                    _lastPoint = screenPoint;
                }
                break;

            case NativeMethods.WM_LBUTTONUP:
                if (_leftDown)
                {
                    _leftDown = false;
                    var wasDrag = _dragged;
                    _dragged = false;
                    if (wasDrag)
                    {
                        DragEnd?.Invoke(this, EventArgs.Empty);
                        break;
                    }

                    if (!overVideo)
                    {
                        break;
                    }

                    var now = DateTime.UtcNow;
                    var isDouble = (now - _lastLeftUp).TotalMilliseconds <= 350 &&
                                   Math.Abs(screenPoint.X - _lastLeftUpPoint.X) < 6 &&
                                   Math.Abs(screenPoint.Y - _lastLeftUpPoint.Y) < 6;

                    _lastLeftUp = now;
                    _lastLeftUpPoint = screenPoint;

                    if (isDouble)
                    {
                        _singleClickTimer.Stop();
                        _pendingClick = null;
                        _lastLeftUp = DateTime.MinValue;
                        DoubleClick?.Invoke(this, screenPoint);
                    }
                    else
                    {
                        _pendingClick = screenPoint;
                        _singleClickTimer.Stop();
                        _singleClickTimer.Start();
                    }
                }
                break;

            case NativeMethods.WM_RBUTTONDOWN:
                if (overVideo)
                {
                    RightClick?.Invoke(this, screenPoint);
                }
                break;

            case NativeMethods.WM_MBUTTONDOWN:
                if (overVideo)
                {
                    MiddleClick?.Invoke(this, screenPoint);
                }
                break;

            case NativeMethods.WM_MOUSEWHEEL:
                if (overVideo)
                {
                    var delta = (short)((data.mouseData >> 16) & 0xFFFF);
                    Wheel?.Invoke(this, new VideoMouseWheelEventArgs(delta, screenPoint));
                }
                break;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Uninstall();
    }
}

public sealed class VideoMouseWheelEventArgs : EventArgs
{
    public VideoMouseWheelEventArgs(int delta, Point screenPoint)
    {
        Delta = delta;
        ScreenPoint = screenPoint;
    }

    public int Delta { get; }
    public Point ScreenPoint { get; }
}

public sealed class PanEventArgs : EventArgs
{
    public PanEventArgs(double deltaX, double deltaY, Point start, Point current)
    {
        DeltaX = deltaX;
        DeltaY = deltaY;
        Start = start;
        Current = current;
    }

    public double DeltaX { get; }
    public double DeltaY { get; }
    public Point Start { get; }
    public Point Current { get; }
}
