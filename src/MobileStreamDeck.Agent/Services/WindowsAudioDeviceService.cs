using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using MobileStreamDeck.Contracts;

namespace MobileStreamDeck.Agent.Services;

/// <summary>
/// Native .NET Windows CoreAudio (<c>IMMDeviceEnumerator</c> + <c>IPolicyConfig</c> + <c>IAudioEndpointVolume</c>) implementation
/// for listing playback devices, reading/switching the default playback device, and reading/setting master volume.
/// </summary>
public sealed class WindowsAudioDeviceService : IAudioDeviceService, IAudioVolumeService
{
    private const uint DeviceStateActive = 0x00000001;
    private const uint ClsCtxAll = 23;
    private const int StgmRead = 0x00000000;
    private const ushort VtLpwstr = 31;
    private static readonly Guid IidAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");

    private static readonly PropertyKey PkeyDeviceFriendlyName = new(
        new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
        14);

    public IReadOnlyList<AudioDeviceInfo> GetPlaybackDevices()
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        IMMDeviceEnumerator? enumerator = null;
        IMMDeviceCollection? collection = null;
        try
        {
            enumerator = CreateDeviceEnumerator();
            var defaultId = GetDefaultDeviceIdSafe(enumerator);

            var hr = enumerator.EnumAudioEndpoints(EDataFlow.Render, DeviceStateActive, out collection);
            if (hr != 0 || collection is null)
            {
                return [];
            }

            if (collection.GetCount(out var count) != 0)
            {
                return [];
            }

            var result = new List<AudioDeviceInfo>((int)count);
            for (uint i = 0; i < count; i++)
            {
                if (collection.Item(i, out var device) != 0 || device is null)
                {
                    continue;
                }

                try
                {
                    if (ReadDeviceInfo(device, defaultId) is { } info)
                    {
                        result.Add(info);
                    }
                }
                finally
                {
                    ReleaseCom(device);
                }
            }

            return result;
        }
        catch
        {
            return [];
        }
        finally
        {
            ReleaseCom(collection);
            ReleaseCom(enumerator);
        }
    }

    public AudioDeviceInfo? GetDefaultPlaybackDevice()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        try
        {
            enumerator = CreateDeviceEnumerator();
            if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out device) != 0 || device is null)
            {
                return null;
            }

            return ReadDeviceInfo(device, defaultId: null, forceDefault: true);
        }
        catch
        {
            return null;
        }
        finally
        {
            ReleaseCom(device);
            ReleaseCom(enumerator);
        }
    }

    public bool TrySetDefaultPlaybackDevice(string deviceId, out string? errorMessage)
    {
        if (!OperatingSystem.IsWindows())
        {
            errorMessage = "Windows CoreAudio is only supported on Windows.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(deviceId))
        {
            errorMessage = "Device identifier is required.";
            return false;
        }

        IPolicyConfig? policyConfig = null;
        try
        {
            policyConfig = CreatePolicyConfig();
            foreach (var role in new[] { ERole.Console, ERole.Multimedia, ERole.Communications })
            {
                var hr = policyConfig.SetDefaultEndpoint(deviceId, role);
                if (hr != 0)
                {
                    errorMessage = $"IPolicyConfig.SetDefaultEndpoint failed for role {role} (HRESULT 0x{hr:X8}).";
                    return false;
                }
            }

            errorMessage = null;
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
        finally
        {
            ReleaseCom(policyConfig);
        }
    }

    public AudioVolumeState? GetMasterVolume()
    {
        AudioVolumeState? snapshot = null;
        TryWithEndpointVolume(
            endpointVolume =>
            {
                if (endpointVolume.GetMasterVolumeLevelScalar(out var scalar) != 0)
                {
                    return (false, null);
                }

                var muted = endpointVolume.GetMute(out var isMuted) == 0 && isMuted;
                var percent = Math.Clamp((int)Math.Round(scalar * 100f), 0, 100);
                snapshot = new AudioVolumeState(percent, muted);
                return (true, null);
            },
            out _);

        return snapshot;
    }

    public bool TrySetMasterVolume(int levelPercent, out string? errorMessage)
    {
        var clamped = Math.Clamp(levelPercent, 0, 100);
        return TryWithEndpointVolume(
            endpointVolume =>
            {
                var setHr = endpointVolume.SetMasterVolumeLevelScalar(clamped / 100f, nint.Zero);
                return setHr == 0
                    ? (true, null)
                    : (false, $"IAudioEndpointVolume.SetMasterVolumeLevelScalar failed (HRESULT 0x{setHr:X8}).");
            },
            out errorMessage);
    }

    public bool TryToggleMute(out AudioVolumeState? updatedVolume, out string? errorMessage)
    {
        AudioVolumeState? snapshot = null;
        var ok = TryWithEndpointVolume(
            endpointVolume =>
            {
                var currentlyMuted = endpointVolume.GetMute(out var isMuted) == 0 && isMuted;
                var nextMuted = !currentlyMuted;
                var muteHr = endpointVolume.SetMute(nextMuted, nint.Zero);
                if (muteHr != 0)
                {
                    return (false, $"IAudioEndpointVolume.SetMute failed (HRESULT 0x{muteHr:X8}).");
                }

                var percent = endpointVolume.GetMasterVolumeLevelScalar(out var scalar) == 0
                    ? Math.Clamp((int)Math.Round(scalar * 100f), 0, 100)
                    : 0;
                snapshot = new AudioVolumeState(percent, nextMuted);
                return (true, null);
            },
            out errorMessage);

        updatedVolume = snapshot;
        return ok;
    }

    private bool TryWithEndpointVolume(
        Func<IAudioEndpointVolume, (bool Success, string? ErrorMessage)> action,
        out string? errorMessage)
    {
        if (!OperatingSystem.IsWindows())
        {
            errorMessage = "Windows CoreAudio is only supported on Windows.";
            return false;
        }

        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        nint endpointPtr = nint.Zero;
        IAudioEndpointVolume? endpointVolume = null;
        try
        {
            enumerator = CreateDeviceEnumerator();
            if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out device) != 0 || device is null)
            {
                errorMessage = "No default Windows audio playback device found.";
                return false;
            }

            var iid = IidAudioEndpointVolume;
            var activateHr = device.Activate(ref iid, ClsCtxAll, nint.Zero, out endpointPtr);
            if (activateHr != 0 || endpointPtr == nint.Zero)
            {
                errorMessage = $"IMMDevice.Activate(IAudioEndpointVolume) failed (HRESULT 0x{activateHr:X8}).";
                return false;
            }

            endpointVolume = (IAudioEndpointVolume)Marshal.GetObjectForIUnknown(endpointPtr);
            var (success, actionError) = action(endpointVolume);
            errorMessage = actionError;
            return success;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
        finally
        {
            ReleaseCom(endpointVolume);
            if (endpointPtr != nint.Zero)
            {
                Marshal.Release(endpointPtr);
            }
            ReleaseCom(device);
            ReleaseCom(enumerator);
        }
    }

    [SupportedOSPlatform("windows")]
    private static IMMDeviceEnumerator CreateDeviceEnumerator() =>
        (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();

    [SupportedOSPlatform("windows")]
    private static IPolicyConfig CreatePolicyConfig() =>
        (IPolicyConfig)new PolicyConfigClientComObject();

    private static AudioDeviceInfo? ReadDeviceInfo(IMMDevice device, string? defaultId, bool forceDefault = false)
    {
        if (device.GetId(out var id) != 0 || string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var name = ReadFriendlyName(device) ?? id;
        var isDefault = forceDefault || string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase);
        return new AudioDeviceInfo(id, name, isDefault);
    }

    private static string? GetDefaultDeviceIdSafe(IMMDeviceEnumerator enumerator)
    {
        IMMDevice? defaultDevice = null;
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out defaultDevice) == 0 &&
                defaultDevice is not null &&
                defaultDevice.GetId(out var id) == 0)
            {
                return id;
            }
        }
        catch
        {
            // No default device available.
        }
        finally
        {
            ReleaseCom(defaultDevice);
        }

        return null;
    }

    private static string? ReadFriendlyName(IMMDevice device)
    {
        IPropertyStore? store = null;
        try
        {
            if (device.OpenPropertyStore(StgmRead, out store) != 0 || store is null)
            {
                return null;
            }

            var key = PkeyDeviceFriendlyName;
            if (store.GetValue(ref key, out var value) != 0)
            {
                return null;
            }

            try
            {
                return value.vt == VtLpwstr && value.data1 != nint.Zero
                    ? Marshal.PtrToStringUni(value.data1)
                    : null;
            }
            finally
            {
                _ = PropVariantClear(ref value);
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            ReleaseCom(store);
        }
    }

    private static void ReleaseCom(object? comObject)
    {
        if (OperatingSystem.IsWindows() && comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant pvar);

    private enum EDataFlow
    {
        Render = 0,
        Capture = 1,
        All = 2
    }

    private enum ERole
    {
        Console = 0,
        Multimedia = 1,
        Communications = 2
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey(Guid fmtid, uint pid)
    {
        public Guid fmtid = fmtid;
        public uint pid = pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public nint data1;
        public nint data2;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject;

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private class PolicyConfigClientComObject;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(EDataFlow dataFlow, uint dwStateMask, out IMMDeviceCollection? ppDevices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice? ppEndpoint);

        [PreserveSig]
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice? ppDevice);

        [PreserveSig]
        int RegisterEndpointNotificationCallback(nint pClient);

        [PreserveSig]
        int UnregisterEndpointNotificationCallback(nint pClient);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig]
        int GetCount(out uint pcDevices);

        [PreserveSig]
        int Item(uint nDevice, out IMMDevice? ppDevice);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, uint dwClsCtx, nint pActivationParams, out nint ppInterface);

        [PreserveSig]
        int OpenPropertyStore(int stgmAccess, out IPropertyStore? ppProperties);

        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string? ppstrId);

        [PreserveSig]
        int GetState(out uint pdwState);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig]
        int GetCount(out uint cProps);

        [PreserveSig]
        int GetAt(uint iProp, out PropertyKey pkey);

        [PreserveSig]
        int GetValue(ref PropertyKey key, out PropVariant pv);

        [PreserveSig]
        int SetValue(ref PropertyKey key, ref PropVariant propvar);

        [PreserveSig]
        int Commit();
    }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig]
        int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out nint ppFormat);

        [PreserveSig]
        int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, out nint ppFormat);

        [PreserveSig]
        int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);

        [PreserveSig]
        int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, nint pEndpointFormat, nint mixFormat);

        [PreserveSig]
        int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, out long pmftDefaultPeriod, out long pmftMinimumPeriod);

        [PreserveSig]
        int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref long pmftPeriod);

        [PreserveSig]
        int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out nint pMode);

        [PreserveSig]
        int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, nint mode);

        [PreserveSig]
        int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, ref PropertyKey key, out PropVariant pv);

        [PreserveSig]
        int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, ref PropertyKey key, ref PropVariant propvar);

        [PreserveSig]
        int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, ERole eRole);

        [PreserveSig]
        int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bVisible);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig]
        int RegisterControlChangeNotify(nint pNotify);

        [PreserveSig]
        int UnregisterControlChangeNotify(nint pNotify);

        [PreserveSig]
        int GetChannelCount(out uint pnChannelCount);

        [PreserveSig]
        int SetMasterVolumeLevel(float fLevelDB, nint pguidEventContext);

        [PreserveSig]
        int SetMasterVolumeLevelScalar(float fLevel, nint pguidEventContext);

        [PreserveSig]
        int GetMasterVolumeLevel(out float pfLevelDB);

        [PreserveSig]
        int GetMasterVolumeLevelScalar(out float pfLevel);

        [PreserveSig]
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, nint pguidEventContext);

        [PreserveSig]
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, nint pguidEventContext);

        [PreserveSig]
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);

        [PreserveSig]
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);

        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, nint pguidEventContext);

        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }
}
