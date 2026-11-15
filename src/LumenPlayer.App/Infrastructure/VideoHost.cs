using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LumenPlayer.App.Infrastructure;

/// <summary>
/// Host dla okna wideo mpv. Tworzy czarne okno potomne i udostępnia uchwyt
/// przekazywany do mpv przez --wid. Dzięki HwndHost obraz jest rysowany
/// bezpośrednio przez mpv (bez kopiowania klatek przez WPF).
/// </summary>
public sealed class VideoHost : HwndHost
{
    private const int WS_CHILD = 0x40000000;
    private const int WS_VISIBLE = 0x10000000;
    private const int WS_CLIPCHILDREN = 0x02000000;
    private const int WS_CLIPSIBLINGS = 0x04000000;
    private const int SS_BLACKRECT = 0x00000004;

    private IntPtr _handle;

    public VideoHost()
    {
        IsHitTestVisible = false;
        Focusable = false;
    }

    public IntPtr VideoHandle => _handle;

    public bool IsCreated => _handle != IntPtr.Zero;

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        _handle = NativeMethods.CreateWindowEx(
            0,
            "static",
            null,
            WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | WS_CLIPSIBLINGS | SS_BLACKRECT,
            0,
            0,
            1,
            1,
            hwndParent.Handle,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        if (_handle == IntPtr.Zero)
        {
            throw new InvalidOperationException("Nie udało się utworzyć okna wideo dla silnika mpv.");
        }

        return new HandleRef(this, _handle);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        if (hwnd.Handle != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(hwnd.Handle);
        }

        _handle = IntPtr.Zero;
    }

    /// <summary>Prostokąt okna wideo w ekranowych pikselach fizycznych.</summary>
    public bool TryGetScreenBounds(out Rect bounds)
    {
        bounds = Rect.Empty;
        if (_handle == IntPtr.Zero || !NativeMethods.GetWindowRect(_handle, out var rect))
        {
            return false;
        }

        bounds = new Rect(rect.Left, rect.Top, rect.Width, rect.Height);
        return bounds.Width > 0 && bounds.Height > 0;
    }

    public bool TryScreenToClient(Point screenPoint, out Point clientPoint)
    {
        clientPoint = default;
        if (_handle == IntPtr.Zero)
        {
            return false;
        }

        var point = new NativeMethods.POINT((int)Math.Round(screenPoint.X), (int)Math.Round(screenPoint.Y));
        if (!NativeMethods.ScreenToClient(_handle, ref point))
        {
            return false;
        }

        clientPoint = new Point(point.X, point.Y);
        return true;
    }

    protected override void OnWindowPositionChanged(Rect rcBoundingBox)
    {
        base.OnWindowPositionChanged(rcBoundingBox);
        // Wymusza odświeżenie okna po zmianie rozmiaru, zanim mpv przerysuje klatkę.
        if (_handle != IntPtr.Zero)
        {
            InvalidateRect(_handle, IntPtr.Zero, true);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);
}
