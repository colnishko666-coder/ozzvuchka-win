using System.Runtime.InteropServices;

namespace Ozzvuchka.App.Services;

/// <summary>Lowers the game's own audio while the voice talks.</summary>
/// <remarks>
/// Windows exposes a volume slider per application through its audio session
/// manager, so the app never touches the system volume: it keys on the game
/// window's process, remembers that process's level, lowers it while the voice
/// talks and puts it back afterwards. When no session can be found — a silenced
/// game, a window that has played nothing yet — ducking is skipped quietly.
/// </remarks>
public sealed class AudioDucker : IDisposable
{
    private int _processId;
    private float _savedVolume = -1;
    private bool _ducked;

    public void Attach(nint window)
    {
        Restore();
        _processId = 0;
        if (window == 0) return;
        GetWindowThreadProcessId(window, out var pid);
        _processId = (int)pid;
    }

    /// <summary>Lowers the game's audio to `factor` of its own level, once.</summary>
    public void Duck(float factor)
    {
        if (_processId == 0 || _ducked) return;
        _ducked = true;
        try
        {
            var session = CoreAudio.TryFindSession(_processId);
            if (session is null) return;
            _savedVolume = session.GetVolume();
            session.SetVolume(Math.Clamp(_savedVolume * Math.Clamp(factor, 0f, 1f), 0f, 1f));
        }
        catch (Exception)
        {
            // No session for that process: nothing to lower
        }
    }

    /// <summary>Puts the game's audio back where it was.</summary>
    public void Restore()
    {
        if (!_ducked) return;
        _ducked = false;
        if (_processId == 0 || _savedVolume < 0)
        {
            _savedVolume = -1;
            return;
        }
        try
        {
            var session = CoreAudio.TryFindSession(_processId);
            session?.SetVolume(_savedVolume);
        }
        catch (Exception)
        {
            // The game closed while the voice was talking
        }
        _savedVolume = -1;
    }

    public void Dispose() => Restore();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);
}

/// <summary>A process's own audio session, through the Core Audio interop.</summary>
internal sealed class CoreAudioSession
{
    private readonly CoreAudio.ISimpleAudioVolume _volume;

    public CoreAudioSession(CoreAudio.ISimpleAudioVolume volume) => _volume = volume;

    public float GetVolume()
    {
        Marshal.ThrowExceptionForHR(_volume.GetMasterVolume(out var level));
        return level;
    }

    public void SetVolume(float level)
    {
        var context = Guid.Empty;
        Marshal.ThrowExceptionForHR(_volume.SetMasterVolume(level, ref context));
    }
}

/// <summary>The few Core Audio pieces a per-application volume slider needs.</summary>
internal static class CoreAudio
{
    /// <summary>The audio session of the process that owns a window, or null.</summary>
    public static CoreAudioSession? TryFindSession(int processId)
    {
        IMMDeviceEnumerator? enumerator = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(0, 0, out var device));
            if (device is null) return null;

            var iid = typeof(IAudioSessionManager2).GUID;
            Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, IntPtr.Zero, out var managerObject));
            if (managerObject is not IAudioSessionManager2 manager) return null;

            Marshal.ThrowExceptionForHR(manager.GetSessionEnumerator(out var sessions));
            if (sessions is null) return null;
            Marshal.ThrowExceptionForHR(sessions.GetCount(out var count));

            for (var i = 0; i < count; i++)
            {
                Marshal.ThrowExceptionForHR(sessions.GetSession(i, out var control));
                if (control is not IAudioSessionControl2 control2) continue;
                Marshal.ThrowExceptionForHR(control2.GetProcessId(out var pid));
                if ((int)pid != processId) continue;

                if (control is ISimpleAudioVolume volume) return new CoreAudioSession(volume);
            }
            return null;
        }
        finally
        {
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    private const int CLSCTX_ALL = 23;

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);

        [PreserveSig]
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object device);
    }

    [ComImport]
    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        // The inherited IAudioSessionManager members come first: a COM vtable is
        // positional, so a short list would call the wrong slot
        [PreserveSig]
        int GetAudioSessionControl(IntPtr audioSessionGuid, int streamFlags, out IAudioSessionControl session);

        [PreserveSig]
        int GetSimpleAudioVolume(IntPtr audioSessionGuid, int streamFlags, out ISimpleAudioVolume volume);

        [PreserveSig]
        int GetSessionEnumerator(out IAudioSessionEnumerator sessionEnumerator);

        [PreserveSig]
        int RegisterSessionNotification(IntPtr client);

        [PreserveSig]
        int UnregisterSessionNotification(IntPtr client);

        [PreserveSig]
        int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId, IntPtr client);

        [PreserveSig]
        int UnregisterDuckNotification(IntPtr client);
    }

    [ComImport]
    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig]
        int GetCount(out int count);

        [PreserveSig]
        int GetSession(int index, out IAudioSessionControl session);
    }

    [ComImport]
    [Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl
    {
        [PreserveSig]
        int GetState(out int state);

        [PreserveSig]
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);

        [PreserveSig]
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);

        [PreserveSig]
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);

        [PreserveSig]
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);

        [PreserveSig]
        int GetGroupingParam(out Guid grouping);

        [PreserveSig]
        int SetGroupingParam(ref Guid grouping, ref Guid context);

        [PreserveSig]
        int RegisterAudioSessionNotification(IntPtr client);

        [PreserveSig]
        int UnregisterAudioSessionNotification(IntPtr client);
    }

    [ComImport]
    [Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        [PreserveSig]
        int GetState(out int state);

        [PreserveSig]
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);

        [PreserveSig]
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);

        [PreserveSig]
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);

        [PreserveSig]
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);

        [PreserveSig]
        int GetGroupingParam(out Guid grouping);

        [PreserveSig]
        int SetGroupingParam(ref Guid grouping, ref Guid context);

        [PreserveSig]
        int RegisterAudioSessionNotification(IntPtr client);

        [PreserveSig]
        int UnregisterAudioSessionNotification(IntPtr client);

        [PreserveSig]
        int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);

        [PreserveSig]
        int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);

        [PreserveSig]
        int GetProcessId(out uint processId);

        [PreserveSig]
        int IsSystemSoundsSession();

        [PreserveSig]
        int SetDuckingPreference(bool enable);
    }

    [ComImport]
    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        [PreserveSig]
        int SetMasterVolume(float level, ref Guid eventContext);

        [PreserveSig]
        int GetMasterVolume(out float level);

        [PreserveSig]
        int SetMute(bool mute, ref Guid eventContext);

        [PreserveSig]
        int GetMute(out bool mute);
    }
}
