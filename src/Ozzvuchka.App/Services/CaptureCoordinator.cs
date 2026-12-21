using System.Runtime.InteropServices;
using WinRT;
using System.Text.RegularExpressions;
using Ozzvuchka.Core.Models;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Ozzvuchka.App.Services;

public enum CaptureState
{
    Stopped,
    Reading,
    NoWindow,
    NoPermission,
    Failed,
}

/// <summary>Reads the subtitle band off a window several times a second.</summary>
/// <remarks>
/// Two ways in. Windows Graphics Capture asks the window for its own frames, so
/// other windows may cover it and it keeps working when it is behind something;
/// when that is unavailable (an older build, a driver that refuses), drawing the
/// screen region the window occupies still works as long as it is on top.
///
/// Either way only the subtitle band's rows are copied, and recognition is
/// throttled to a few samples a second — many times more often than a game
/// changes a line, but cheap enough for the OCR to keep up.
/// </remarks>
public sealed class CaptureCoordinator
{
    /// <summary>Called with the line that was read and how many reads in a row matched it.</summary>
    public event Action<string, int>? LineRead;

    /// <summary>Called when reading cannot start, or stops, with a short reason code.</summary>
    public event Action<string>? Failed;

    /// <summary>Called when the state changes, for the status line in the app.</summary>
    public event Action<CaptureState>? StateChanged;

    private readonly object _gate = new();
    private GraphicsCaptureItem? _item;
    private Direct3D11CaptureFramePool? _pool;
    private GraphicsCaptureSession? _session;
    private OcrEngine? _ocr;
    private Fraction _region = new(0.02f, 0.78f, 0.96f, 0.20f);
    private int _intervalMs = 250;
    private long _lastSampleMs;
    private int _busy;
    private string _candidate = string.Empty;
    private int _candidateReads;
    private bool _running;
    private CancellationTokenSource? _fallbackLoop;
    private nint _gdWindow;
    private int _reportCount;
    private string _lastLoggedLine = "\u0000";

    public CaptureState State { get; private set; } = CaptureState.Stopped;

    /// <summary>The window being read, for the list on the main page.</summary>
    public nint WindowHandle { get; private set; }

    public string WindowTitle { get; private set; } = string.Empty;

    /// <summary>True when the frames come from the screen rather than the window.</summary>
    public bool IsFallback { get; private set; }

    public void Start(nint window, string title, Fraction region, string[] languages, int intervalMs)
        => Start(window, title, region, languages, intervalMs, false);

    /// <summary>Starts reading, honouring the backend the settings asked for.</summary>
    public void Start(nint window, string title, Fraction region, string[] languages, int intervalMs, bool screenCopyFirst)
    {
        Stop();
        WindowHandle = window;
        WindowTitle = title;
        _region = region;
        _intervalMs = Math.Max(100, intervalMs);
        _gdWindow = window;

        if (window == 0)
        {
            SetState(CaptureState.NoWindow);
            Failed?.Invoke("no-window");
            return;
        }

        _ocr = CreateEngine(languages);
        if (_ocr is null)
        {
            SetState(CaptureState.Failed);
            Failed?.Invoke("no-ocr");
            return;
        }
        SpeechService.Log($"capture start hwnd={window} title='{title}' backend={(screenCopyFirst ? "screen" : "window")}");

        // Screen copy cannot see a window that is covered, so it is only ever the
        // fallback unless the user picked it on purpose
        if (!screenCopyFirst)
        {
            try
            {
                StartWindowCapture(window);
                IsFallback = false;
                SetState(CaptureState.Reading);
                SpeechService.Log("capture running: window");
                return;
            }
            catch (Exception ex)
            {
                // The window refused to be captured: copy the screen region instead
                SpeechService.Log($"window capture failed, trying screen: {ex.GetType().Name}: {ex.Message}");
            }
        }

        try
        {
            StartScreenLoop(window);
            IsFallback = true;
            SetState(CaptureState.Reading);
            SpeechService.Log("capture running: screen");
        }
        catch (Exception ex)
        {
            SetState(CaptureState.Failed);
            Failed?.Invoke(ex.Message);
        }
    }

    public void Stop()
    {
        _fallbackLoop?.Cancel();
        _fallbackLoop = null;
        try
        {
            _session?.Dispose();
            _pool?.Dispose();
        }
        catch (Exception)
        {
            // Already gone
        }
        _session = null;
        _pool = null;
        _item = null;
        _candidate = string.Empty;
        _candidateReads = 0;
        if (State != CaptureState.Stopped) SetState(CaptureState.Stopped);
    }

    private void SetState(CaptureState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }

    private static OcrEngine? CreateEngine(string[] languages)
    {
        foreach (var tag in languages)
        {
            try
            {
                var engine = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language(tag));
                if (engine is not null) return engine;
            }
            catch (Exception)
            {
                // That language pack is missing; the next one may be there
            }
        }
        // Falling back to whatever the user profile has still reads clean captions
        return OcrEngine.TryCreateFromUserProfileLanguages();
    }

    // MARK: - Windows Graphics Capture

    private void StartWindowCapture(nint window)
    {
        var item = CreateItemForWindow(window);
        if (item is null) throw new InvalidOperationException("capture-unavailable");
        _item = item;

        var device = Microsoft.Graphics.Canvas.CanvasDevice.GetSharedDevice();
        var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(
            device,
            DirectXPixelFormat.B8G8R8A8UIntNormalized,
            2,
            item.Size);
        _pool = pool;
        pool.FrameArrived += OnFrameArrived;

        var session = pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled = false;
        _session = session;
        session.StartCapture();
    }

    private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            var now = Environment.TickCount64;
            using var frame = sender.TryGetNextFrame();
            if (frame is null || now - _lastSampleMs < _intervalMs)
            {
                Interlocked.Exchange(ref _busy, 0);
                return;
            }
            _lastSampleMs = now;

            _ = RecogniseFrameAsync(frame);
        }
        catch (Exception)
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private async Task RecogniseFrameAsync(Direct3D11CaptureFrame frame)
    {
        try
        {
            using var bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(
                frame.Surface, BitmapAlphaMode.Ignore).AsTask().ConfigureAwait(false);
            if (bitmap is null) return;

            var bytes = ReadPixels(bitmap, out var width, out var height);
            var band = CropBand(bytes, width, height, out var bandWidth, out var bandHeight);
            await RecogniseAndReportAsync(band, bandWidth, bandHeight).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A frame dropped during a resize or while minimising is normal
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    /// <summary>Copies a bitmap's pixels out in one go.</summary>
    private static unsafe byte[] ReadPixels(SoftwareBitmap bitmap, out int width, out int height)
    {
        width = bitmap.PixelWidth;
        height = bitmap.PixelHeight;
        var size = width * height * 4;
        var bytes = new byte[size];

        using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
        using var reference = buffer.CreateReference();
        var access = reference.As<IMemoryBufferByteAccess>();
        access.GetBuffer(out var source, out _);
        var planed = buffer.GetPlaneDescription(0);

        fixed (byte* destination = bytes)
        {
            if (planed.Stride == width * 4)
            {
                System.Buffer.MemoryCopy(source + planed.StartIndex, destination, size, size);
            }
            else
            {
                for (var row = 0; row < height; row++)
                {
                    System.Buffer.MemoryCopy(
                        source + planed.StartIndex + row * planed.Stride,
                        destination + row * width * 4,
                        width * 4,
                        width * 4);
                }
            }
        }
        return bytes;
    }

    /// <summary>Cuts the subtitle band out of a full frame.</summary>
    /// <remarks>
    /// Only the band's own rows end up in the OCR input, so nothing outside it can
    /// be mistaken for a subtitle and the recogniser sees far less noise.
    /// </remarks>
    private byte[] CropBand(byte[] pixels, int width, int height, out int bandWidth, out int bandHeight)
    {
        var x = Math.Clamp((int)Math.Round(width * _region.X), 0, width - 1);
        var y = Math.Clamp((int)Math.Round(height * _region.Y), 0, height - 1);
        var w = Math.Clamp((int)Math.Round(width * _region.Width), 16, width - x);
        var h = Math.Clamp((int)Math.Round(height * _region.Height), 16, height - y);
        bandWidth = w;
        bandHeight = h;
        return CropBand(pixels, width, height, x, y, w, h);
    }

    private static byte[] CropBand(byte[] pixels, int width, int height, int x, int y, int w, int h)
    {
        var rowBytes = w * 4;
        var cropped = new byte[rowBytes * h];
        for (var row = 0; row < h; row++)
        {
            var offset = ((y + row) * width + x) * 4;
            System.Buffer.BlockCopy(pixels, offset, cropped, row * rowBytes, rowBytes);
        }
        return cropped;
    }

    // MARK: - Screen copy

    private void StartScreenLoop(nint window)
    {
        var cts = new CancellationTokenSource();
        _fallbackLoop = cts;
        _ = Task.Run(() => ScreenLoopAsync(window, cts.Token), CancellationToken.None);
    }

    private async Task ScreenLoopAsync(nint window, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var started = Environment.TickCount64;
            try
            {
                var pixels = GrabScreen(window, out var width, out var height);
                if (pixels is not null && width > 0 && height > 0)
                {
                    var band = CropBand(pixels, width, height, out var bw, out var bh);
                    await RecogniseAndReportAsync(band, bw, bh).ConfigureAwait(false);
                }
                else if (_reportCount == 0)
                {
                    SpeechService.Log("screen loop: no pixels yet (window minimised?)");
                }
            }
            catch (Exception ex)
            {
                // The window may be minimised or between sizes
                if (_reportCount == 0) SpeechService.Log($"screen loop failed: {ex.GetType().Name}: {ex.Message}");
            }

            var spent = Environment.TickCount64 - started;
            var wait = Math.Max(30, _intervalMs - (int)spent);
            try
            {
                await Task.Delay(wait, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private static byte[]? GrabScreen(nint window, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (!GetClientRect(window, out var client)) return null;
        var origin = new POINT { X = 0, Y = 0 };
        if (!ClientToScreen(window, ref origin)) return null;
        width = client.Right - client.Left;
        height = client.Bottom - client.Top;
        if (width < 64 || height < 64) return null;

        var screenDc = GetDC(0);
        var memoryDc = CreateCompatibleDC(screenDc);
        var bitmap = CreateCompatibleBitmap(screenDc, width, height);
        var previous = SelectObject(memoryDc, bitmap);
        try
        {
            // PrintWindow asks the window to draw itself, so it still works when
            // something else is on top of it; copying straight off the screen is
            // the fallback for windows that refuse to paint into a foreign DC
            if (!PrintWindow(window, memoryDc, PW_CLIENTONLY | PW_RENDERFULLCONTENT))
            {
                if (!BitBlt(memoryDc, 0, 0, width, height, screenDc, origin.X, origin.Y, SRCCOPY | CAPTUREBLT))
                {
                    return null;
                }
            }

            var info = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = BI_RGB,
                },
            };
            var pixels = new byte[width * height * 4];
            var got = GetDIBits(memoryDc, bitmap, 0, (uint)height, pixels, ref info, DIB_RGB_COLORS);
            return got == 0 ? null : pixels;
        }
        finally
        {
            SelectObject(memoryDc, previous);
            DeleteObject(bitmap);
            DeleteDC(memoryDc);
            ReleaseDC(0, screenDc);
        }
    }

    // MARK: - Recognition

    /// <summary>Runs the OCR on the band and reports the line.</summary>
    private async Task RecogniseAndReportAsync(byte[] bgra, int width, int height)
    {
        var engine = _ocr;
        if (engine is null || width <= 0 || height <= 0) return;

        // A subtitle band from a small window is only a few dozen pixels tall,
        // which the recogniser reads badly; doubling it costs nothing and fixes that
        if (height < 220 && width * 2 <= OcrEngine.MaxImageDimension)
        {
            bgra = Upscale2x(bgra, width, height, out width, out height);
        }

        using var bitmap = ToSoftwareBitmap(bgra, width, height);
        if (bitmap is null) return;

        var result = await engine.RecognizeAsync(bitmap).AsTask().ConfigureAwait(false);
        Report(ReadLine(result));
    }

    /// <summary>Doubles a BGRA picture with nearest sampling.</summary>
    /// <remarks>
    /// Nearest is deliberate: a smoothed edge turns crisp subtitle letters into
    /// grey mush, and the recogniser does better with blocky ones.
    /// </remarks>
    private static byte[] Upscale2x(byte[] source, int width, int height, out int outWidth, out int outHeight)
    {
        outWidth = width * 2;
        outHeight = height * 2;
        var target = new byte[outWidth * outHeight * 4];
        for (var y = 0; y < outHeight; y++)
        {
            var sourceRow = (y / 2) * width * 4;
            var targetRow = y * outWidth * 4;
            for (var x = 0; x < outWidth; x++)
            {
                var sourceColumn = (x / 2) * 4;
                System.Buffer.BlockCopy(source, sourceRow + sourceColumn, target, targetRow + x * 4, 4);
            }
        }
        return target;
    }

    /// <summary>Wraps raw pixels as the bitmap the OCR engine wants.</summary>
    private static SoftwareBitmap? ToSoftwareBitmap(byte[] bgra, int width, int height)
    {
        using var writer = new DataWriter();
        writer.WriteBytes(bgra);
        var buffer = writer.DetachBuffer();
        return SoftwareBitmap.CreateCopyFromBuffer(
            buffer, BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
    }

    /// <summary>Joins the recognised lines in reading order, dropping the noise.</summary>
    private static string ReadLine(OcrResult result)
    {
        if (result.Lines.Count == 0) return string.Empty;

        // The crop is already the subtitle band, so the lines the engine returns
        // are the subtitle; a fourth line is almost always other on-screen text
        var parts = result.Lines
            .Select(l => l.Text.Trim())
            .Where(t => t.Length >= 2)
            .Take(3)
            .ToList();
        var joined = string.Join(' ', parts);
        return Regex.Replace(joined, @"\s+", " ").Trim();
    }

    private void Report(string line)
    {
        // Only a change is logged: repeating the same empty read every few
        // seconds would bury the lines that matter under noise
        if (line != _lastLoggedLine)
        {
            _lastLoggedLine = line;
            SpeechService.Log($"capture read '{line}' ({line.Length} chars)");
        }

        int reads;
        if (line.Length == 0)
        {
            lock (_gate)
            {
                _candidate = string.Empty;
                _candidateReads = 0;
            }
            reads = 0;
        }
        else
        {
            lock (_gate)
            {
                if (line == _candidate) _candidateReads++;
                else
                {
                    _candidate = line;
                    _candidateReads = 1;
                }
                reads = _candidateReads;
            }
        }
        LineRead?.Invoke(line, reads);
    }

    // MARK: - Window enumeration

    /// <summary>A window the user can pick.</summary>
    public sealed record WindowInfo(nint Handle, string Title, string Process, bool LooksLikeRemotePlay);

    /// <summary>Every visible top-level window with a title, ours excluded.</summary>
    public static List<WindowInfo> ListWindows()
    {
        var list = new List<WindowInfo>();
        var own = GetCurrentProcessId();
        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd)) return true;
            var length = GetWindowTextLength(hWnd);
            if (length == 0) return true;

            var title = new System.Text.StringBuilder(length + 1);
            if (GetWindowText(hWnd, title, title.Capacity) == 0) return true;

            GetWindowThreadProcessId(hWnd, out var pid);
            if (pid == own) return true;

            // Tool windows and the shell's own windows are not games
            var exStyle = GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64();
            if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;

            if (!GetClientRect(hWnd, out var client)) return true;
            if (client.Right - client.Left < 320 || client.Bottom - client.Top < 200) return true;

            var process = string.Empty;
            try
            {
                process = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName;
            }
            catch (Exception)
            {
                // The process ended while we were looking
            }

            var remotePlay = process.Contains("RemotePlay", StringComparison.OrdinalIgnoreCase)
                || process.Contains("chiaki", StringComparison.OrdinalIgnoreCase)
                || title.ToString().Contains("Remote Play", StringComparison.OrdinalIgnoreCase);

            list.Add(new WindowInfo(hWnd, title.ToString(), process, remotePlay));
            return true;
        }, 0);

        // The Remote Play window first: for this app it is almost always the one
        return list.OrderByDescending(w => w.LooksLikeRemotePlay)
            .ThenBy(w => w.Title)
            .ToList();
    }

    /// <summary>Puts the picked window on top, so a screen copy can see it.</summary>
    public static void BringToFront(nint window)
    {
        if (window == 0) return;
        ShowWindow(window, SW_RESTORE);
        SetWindowPos(window, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
        SetForegroundWindow(window);
    }

    private static GraphicsCaptureItem? CreateItemForWindow(nint hwnd)
    {
        // The item's own activation factory also implements the interop interface
        // that can build an item from a plain window handle
        var factoryIid = typeof(IGraphicsCaptureItemInterop).GUID;
        if (GetActivationFactory("Windows.Graphics.Capture.GraphicsCaptureItem", ref factoryIid)
            is not IGraphicsCaptureItemInterop interop) return null;

        var iid = typeof(GraphicsCaptureItem).GUID;
        var pointer = interop.CreateForWindow(hwnd, ref iid);
        if (pointer == IntPtr.Zero) return null;
        try
        {
            return MarshalInspectable<GraphicsCaptureItem>.FromAbi(pointer);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    /// <summary>Asks Windows for the activation factory of a runtime class.</summary>
    /// <remarks>
    /// Needed because a plain window handle is not something the projected WinRT
    /// API accepts: only the factory's own interop interface can build the item.
    /// </remarks>
    private static object? GetActivationFactory(string runtimeClassName, ref Guid iid)
    {
        if (WindowsCreateString(runtimeClassName, runtimeClassName.Length, out var name) < 0) return null;
        try
        {
            if (RoGetActivationFactory(name, ref iid, out var factory) < 0 || factory == IntPtr.Zero) return null;
            try
            {
                return Marshal.GetObjectForIUnknown(factory);
            }
            finally
            {
                Marshal.Release(factory);
            }
        }
        finally
        {
            WindowsDeleteString(name);
        }
    }

    // MARK: - Native

    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080;
    private const int SRCCOPY = 0x00CC0020;
    private const int CAPTUREBLT = 0x40000000;
    private const uint BI_RGB = 0;
    private const uint DIB_RGB_COLORS = 0;
    private const int SW_RESTORE = 9;
    private static readonly nint HWND_TOP = 0;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_SHOWWINDOW = 0x0040;

    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint hWnd, System.Text.StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(nint hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint hWnd, nint hDC);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint hdc);

    // Asks a window to draw itself into the given DC, even when it is covered
    private const uint PW_CLIENTONLY = 0x1;
    private const uint PW_RENDERFULLCONTENT = 0x2;

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(nint hwnd, nint hdc, uint flags);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint hdc);

    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleBitmap(nint hdc, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint hdc, nint h);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint ho);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(nint hdcDest, int xDest, int yDest, int width, int height,
        nint hdcSrc, int xSrc, int ySrc, int rop);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(nint hdc, nint hbm, uint start, uint lines, byte[] bits,
        ref BITMAPINFO info, uint usage);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentProcessId();

    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int RoGetActivationFactory(nint activatableClassId, ref Guid iid, out nint factory);

    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int WindowsCreateString(
        [MarshalAs(UnmanagedType.LPWStr)] string sourceString, int length, out nint hstring);

    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int WindowsDeleteString(nint hstring);

    [ComImport]
    [Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private unsafe interface IMemoryBufferByteAccess
    {
        void GetBuffer(out byte* buffer, out uint capacity);
    }

    [ComImport]
    [Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow([In] nint window, [In] ref Guid iid);

        IntPtr CreateForMonitor([In] nint monitor, [In] ref Guid iid);
    }
}
