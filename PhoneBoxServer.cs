using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace PhoneBoxGT7304
{
    internal static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll")]
        public static extern ulong GetTickCount64();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool LockWorkStation();

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsIconic(IntPtr hWnd);

        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint WM_APPCOMMAND = 0x0319;
        public const int APPCOMMAND_MEDIA_NEXTTRACK = 11;
        public const int APPCOMMAND_MEDIA_PREVIOUSTRACK = 12;
        public const int APPCOMMAND_MEDIA_STOP = 13;
        public const int APPCOMMAND_MEDIA_PLAY_PAUSE = 14;
        public const int SW_RESTORE = 9;
    }

    internal static class VolumeController
    {
        [ComImport]
        [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorCom { }

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int NotImpl1();
            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport]
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out uint pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        private static IAudioEndpointVolume GetEndpointVolume()
        {
            IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDevice device;
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device == null) return null;
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object obj;
            if (device.Activate(ref iid, 23, IntPtr.Zero, out obj) != 0) return null;
            return obj as IAudioEndpointVolume;
        }

        public static void GetVolume(out int percent, out bool muted)
        {
            percent = 50;
            muted = false;
            try
            {
                IAudioEndpointVolume ep = GetEndpointVolume();
                if (ep == null) return;
                float scalar;
                if (ep.GetMasterVolumeLevelScalar(out scalar) == 0)
                {
                    percent = (int)Math.Round(Math.Max(0f, Math.Min(1f, scalar)) * 100f);
                }
                bool m;
                if (ep.GetMute(out m) == 0) muted = m;
            }
            catch { }
        }

        public static bool SetVolume(int percent)
        {
            try
            {
                IAudioEndpointVolume ep = GetEndpointVolume();
                if (ep == null) return false;
                float scalar = Math.Max(0, Math.Min(100, percent)) / 100.0f;
                Guid ctx = Guid.Empty;
                ep.SetMasterVolumeLevelScalar(scalar, ref ctx);
                if (percent > 0) ep.SetMute(false, ref ctx);
                return true;
            }
            catch { return false; }
        }

        public static bool ToggleMute()
        {
            try
            {
                IAudioEndpointVolume ep = GetEndpointVolume();
                if (ep == null) return false;
                bool m;
                ep.GetMute(out m);
                Guid ctx = Guid.Empty;
                ep.SetMute(!m, ref ctx);
                return true;
            }
            catch { return false; }
        }
    }

    internal static class WinRtHelper
    {
        public static T WaitOp<T>(IAsyncOperation<T> op, int timeoutMs)
        {
            ManualResetEvent ev = new ManualResetEvent(false);
            Exception err = null;
            T result = default(T);
            op.Completed = delegate(IAsyncOperation<T> info, AsyncStatus st)
            {
                try
                {
                    if (st == AsyncStatus.Completed) result = info.GetResults();
                    else if (st == AsyncStatus.Error) err = info.ErrorCode;
                }
                catch (Exception ex)
                {
                    err = ex;
                }
                ev.Set();
            };
            if (!ev.WaitOne(timeoutMs))
            {
                throw new TimeoutException("WinRT operation timed out");
            }
            if (err != null) throw err;
            return result;
        }
    }

    internal sealed class KeyHelper
    {
        private static readonly Dictionary<string, byte> KeyMap = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
        {
            { "CTRL", 0x11 }, { "CONTROL", 0x11 }, { "LCTRL", 0xA2 }, { "RCTRL", 0xA3 },
            { "ALT", 0x12 }, { "MENU", 0x12 }, { "LALT", 0xA4 }, { "RALT", 0xA5 },
            { "SHIFT", 0x10 }, { "LSHIFT", 0xA0 }, { "RSHIFT", 0xA1 },
            { "WIN", 0x5B }, { "LWIN", 0x5B }, { "RWIN", 0x5C },
            { "ENTER", 0x0D }, { "RETURN", 0x0D }, { "TAB", 0x09 }, { "SPACE", 0x20 },
            { "ESC", 0x1B }, { "ESCAPE", 0x1B }, { "BACK", 0x08 }, { "BACKSPACE", 0x08 },
            { "DEL", 0x2E }, { "DELETE", 0x2E }, { "INS", 0x2D }, { "INSERT", 0x2D },
            { "HOME", 0x24 }, { "END", 0x23 }, { "PGUP", 0x21 }, { "PGDN", 0x22 },
            { "UP", 0x26 }, { "DOWN", 0x28 }, { "LEFT", 0x25 }, { "RIGHT", 0x27 },
            { "PRINTSCREEN", 0x2C }, { "PRTSC", 0x2C }, { "SNAPSHOT", 0x2C },
            { "PAUSE", 0x13 }, { "CAPSLOCK", 0x14 },
            { "VOLUME_MUTE", 0xAD }, { "MUTE", 0xAD },
            { "VOLUME_DOWN", 0xAE }, { "VOL_DOWN", 0xAE },
            { "VOLUME_UP", 0xAF }, { "VOL_UP", 0xAF },
            { "MEDIA_NEXT", 0xB0 }, { "NEXT", 0xB0 },
            { "MEDIA_PREV", 0xB1 }, { "PREV", 0xB1 },
            { "MEDIA_STOP", 0xB2 }, { "STOP", 0xB2 },
            { "MEDIA_PLAY_PAUSE", 0xB3 }, { "PLAY_PAUSE", 0xB3 },
            { "PLUS", 0xBB }, { "MINUS", 0xBD }, { "COMMA", 0xBC }, { "PERIOD", 0xBE }
        };

        static KeyHelper()
        {
            for (int i = 1; i <= 24; i++)
            {
                KeyMap["F" + i] = (byte)(0x6F + i);
            }
            for (char c = 'A'; c <= 'Z'; c++)
            {
                KeyMap[c.ToString()] = (byte)c;
            }
            for (char d = '0'; d <= '9'; d++)
            {
                KeyMap[d.ToString()] = (byte)d;
            }
        }

        private static bool IsExtendedKey(byte vk)
        {
            return (vk >= 0xAD && vk <= 0xB3) ||
                   vk == 0x5B || vk == 0x5C ||
                   (vk >= 0x21 && vk <= 0x28) ||
                   vk == 0x2D || vk == 0x2E || vk == 0x2C;
        }

        public static bool SendCombo(string combo)
        {
            if (string.IsNullOrEmpty(combo)) return false;
            string[] parts = combo.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            List<byte> keys = new List<byte>();

            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                byte vk;
                if (!KeyMap.TryGetValue(token, out vk))
                {
                    return false;
                }
                keys.Add(vk);
            }

            if (keys.Count == 0) return false;

            for (int i = 0; i < keys.Count; i++)
            {
                uint flags = IsExtendedKey(keys[i]) ? NativeMethods.KEYEVENTF_EXTENDEDKEY : 0;
                NativeMethods.keybd_event(keys[i], 0, flags, UIntPtr.Zero);
            }

            Thread.Sleep(25);

            for (int i = keys.Count - 1; i >= 0; i--)
            {
                uint flags = NativeMethods.KEYEVENTF_KEYUP;
                if (IsExtendedKey(keys[i])) flags |= NativeMethods.KEYEVENTF_EXTENDEDKEY;
                NativeMethods.keybd_event(keys[i], 0, flags, UIntPtr.Zero);
            }
            return true;
        }
    }

    internal sealed class MediaController
    {
        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private readonly object _mgrLock = new object();

        private GlobalSystemMediaTransportControlsSessionManager GetManager()
        {
            lock (_mgrLock)
            {
                if (_manager == null)
                {
                    try
                    {
                        _manager = WinRtHelper.WaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync(), 2500);
                    }
                    catch
                    {
                        _manager = null;
                    }
                }
                return _manager;
            }
        }

        private static bool IsSpotifyId(string appId)
        {
            return !string.IsNullOrEmpty(appId) && appId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsBrowserId(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return false;
            string low = appId.ToLowerInvariant();
            return low.IndexOf("chrome") >= 0 || low.IndexOf("msedge") >= 0 ||
                   low.IndexOf("brave") >= 0 || low.IndexOf("firefox") >= 0 ||
                   low.IndexOf("opera") >= 0 || low.IndexOf("vivaldi") >= 0;
        }

        private static bool HasYouTubeWindowOpen(out IntPtr ytHwnd, out string ytTitle)
        {
            IntPtr foundHwnd = IntPtr.Zero;
            string foundTitle = "";
            NativeMethods.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!NativeMethods.IsWindowVisible(hWnd)) return true;
                StringBuilder sb = new StringBuilder(512);
                NativeMethods.GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString();
                if (title.IndexOf("YouTube", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                    try
                    {
                        Process proc = Process.GetProcessById((int)pid);
                        if (IsBrowserId(proc.ProcessName))
                        {
                            foundHwnd = hWnd;
                            foundTitle = title;
                            return false;
                        }
                    }
                    catch { }
                }
                return true;
            }, IntPtr.Zero);

            ytHwnd = foundHwnd;
            ytTitle = foundTitle;
            return foundHwnd != IntPtr.Zero;
        }

        private static IntPtr FindSpotifyHwnd(out string windowTitle)
        {
            windowTitle = "";
            Process[] procs = Process.GetProcessesByName("Spotify");
            for (int i = 0; i < procs.Length; i++)
            {
                if (procs[i].MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(procs[i].MainWindowTitle))
                {
                    windowTitle = procs[i].MainWindowTitle;
                    return procs[i].MainWindowHandle;
                }
            }
            return IntPtr.Zero;
        }

        private readonly object _artLock = new object();
        private string _artKey = "";
        private string _artId = "";
        private byte[] _artBytes = null;
        private string _artMime = "image/jpeg";

        public bool GetArtwork(out byte[] bytes, out string mime)
        {
            lock (_artLock)
            {
                bytes = _artBytes;
                mime = _artMime;
                return bytes != null && bytes.Length > 0;
            }
        }

        private string TryCacheArtwork(string key, Windows.Storage.Streams.IRandomAccessStreamReference thumb)
        {
            if (thumb == null || string.IsNullOrEmpty(key)) return "";
            lock (_artLock)
            {
                if (_artKey == key && _artBytes != null) return _artId;
            }
            try
            {
                Windows.Storage.Streams.IRandomAccessStreamWithContentType stream = WinRtHelper.WaitOp(thumb.OpenReadAsync(), 800);
                if (stream == null || stream.Size == 0 || stream.Size > 2 * 1024 * 1024) return "";
                uint sz = (uint)stream.Size;
                byte[] buf = new byte[sz];
                using (Windows.Storage.Streams.DataReader reader = new Windows.Storage.Streams.DataReader(stream.GetInputStreamAt(0)))
                {
                    WinRtHelper.WaitOp(reader.LoadAsync(sz), 800);
                    reader.ReadBytes(buf);
                }
                string ct = string.IsNullOrEmpty(stream.ContentType) ? "image/jpeg" : stream.ContentType;
                stream.Dispose();
                string newId = Math.Abs(key.GetHashCode()).ToString(CultureInfo.InvariantCulture);
                lock (_artLock)
                {
                    _artKey = key;
                    _artBytes = buf;
                    _artMime = ct;
                    _artId = newId;
                    return newId;
                }
            }
            catch { return ""; }
        }

        public Dictionary<string, object> GetMediaSnapshot()
        {
            Dictionary<string, object> sp = new Dictionary<string, object>
            {
                { "active", false }, { "playing", false }, { "title", "" }, { "artist", "" },
                { "album", "" }, { "posSec", 0 }, { "durSec", 0 }, { "artId", "" }
            };
            Dictionary<string, object> yt = new Dictionary<string, object>
            {
                { "active", false }, { "playing", false }, { "title", "" }, { "artist", "" },
                { "album", "" }, { "posSec", 0 }, { "durSec", 0 }, { "artId", "" }
            };

            try
            {
                GlobalSystemMediaTransportControlsSessionManager mgr = GetManager();
                if (mgr != null)
                {
                    IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions = mgr.GetSessions();
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        GlobalSystemMediaTransportControlsSession s = sessions[i];
                        string appId = s.SourceAppUserModelId ?? "";
                        GlobalSystemMediaTransportControlsSessionPlaybackInfo pinfo = s.GetPlaybackInfo();
                        bool isPlaying = pinfo != null && pinfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                        string title = "";
                        string artist = "";
                        string album = "";
                        string artId = "";
                        int posSec = 0;
                        int durSec = 0;

                        try
                        {
                            GlobalSystemMediaTransportControlsSessionTimelineProperties tl = s.GetTimelineProperties();
                            if (tl != null)
                            {
                                double dur = tl.EndTime.TotalSeconds;
                                double pos = tl.Position.TotalSeconds;
                                if (isPlaying && tl.LastUpdatedTime.Year >= 2020)
                                {
                                    pos += (DateTimeOffset.UtcNow - tl.LastUpdatedTime).TotalSeconds;
                                }
                                if (dur > 0)
                                {
                                    durSec = (int)Math.Round(dur);
                                    posSec = (int)Math.Max(0, Math.Min(durSec, Math.Round(pos)));
                                }
                            }
                        }
                        catch { }

                        try
                        {
                            GlobalSystemMediaTransportControlsSessionMediaProperties props = WinRtHelper.WaitOp(s.TryGetMediaPropertiesAsync(), 800);
                            if (props != null)
                            {
                                title = props.Title ?? "";
                                artist = props.Artist ?? "";
                                album = props.AlbumTitle ?? "";
                                if (props.Thumbnail != null && !string.IsNullOrEmpty(title))
                                {
                                    artId = TryCacheArtwork(appId + "|" + title + "|" + artist, props.Thumbnail);
                                }
                            }
                        }
                        catch { }

                        if (IsSpotifyId(appId))
                        {
                            sp["active"] = true;
                            sp["playing"] = isPlaying;
                            sp["title"] = title;
                            sp["artist"] = artist;
                            sp["album"] = album;
                            sp["posSec"] = posSec;
                            sp["durSec"] = durSec;
                            sp["artId"] = artId;
                        }
                        else if (IsBrowserId(appId))
                        {
                            bool alreadyPlaying = (bool)yt["playing"];
                            if (!(bool)yt["active"] || (isPlaying && !alreadyPlaying))
                            {
                                yt["active"] = true;
                                yt["playing"] = isPlaying;
                                yt["title"] = title;
                                yt["artist"] = artist;
                                yt["album"] = album;
                                yt["posSec"] = posSec;
                                yt["durSec"] = durSec;
                                yt["artId"] = artId;
                            }
                        }
                    }
                }
            }
            catch { }

            if (!(bool)sp["active"])
            {
                string spWinTitle;
                if (FindSpotifyHwnd(out spWinTitle) != IntPtr.Zero)
                {
                    sp["active"] = true;
                    if (!string.Equals(spWinTitle, "Spotify", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(spWinTitle, "Spotify Free", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(spWinTitle, "Spotify Premium", StringComparison.OrdinalIgnoreCase))
                    {
                        sp["title"] = spWinTitle;
                        sp["playing"] = true;
                    }
                }
            }

            if (!(bool)yt["active"])
            {
                IntPtr ytHwnd;
                string ytWinTitle;
                if (HasYouTubeWindowOpen(out ytHwnd, out ytWinTitle))
                {
                    yt["active"] = true;
                    yt["title"] = ytWinTitle.Replace(" - YouTube", "").Trim();
                }
            }

            return new Dictionary<string, object>
            {
                { "spotify", sp },
                { "youtube", yt }
            };
        }

        public bool ExecuteExclusive(string target, string cmd, out string detail)
        {
            detail = "";
            string normTarget = (target ?? "spotify").Trim().ToLowerInvariant();
            string normCmd = (cmd ?? "toggle").Trim().ToLowerInvariant();

            GlobalSystemMediaTransportControlsSession targetSession = null;
            try
            {
                GlobalSystemMediaTransportControlsSessionManager mgr = GetManager();
                if (mgr != null)
                {
                    IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions = mgr.GetSessions();
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        GlobalSystemMediaTransportControlsSession s = sessions[i];
                        string appId = s.SourceAppUserModelId ?? "";
                        if (normTarget == "spotify" && IsSpotifyId(appId))
                        {
                            targetSession = s;
                            break;
                        }
                        if (normTarget == "youtube" && IsBrowserId(appId))
                        {
                            GlobalSystemMediaTransportControlsSessionPlaybackInfo pinfo = s.GetPlaybackInfo();
                            if (targetSession == null || (pinfo != null && pinfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing))
                            {
                                targetSession = s;
                            }
                        }
                    }
                }
            }
            catch { }

            if (targetSession != null)
            {
                try
                {
                    bool ok = false;
                    if (normCmd == "toggle" || normCmd == "play_pause")
                        ok = WinRtHelper.WaitOp(targetSession.TryTogglePlayPauseAsync(), 1500);
                    else if (normCmd == "next")
                        ok = WinRtHelper.WaitOp(targetSession.TrySkipNextAsync(), 1500);
                    else if (normCmd == "prev")
                        ok = WinRtHelper.WaitOp(targetSession.TrySkipPreviousAsync(), 1500);
                    else if (normCmd == "pause")
                        ok = WinRtHelper.WaitOp(targetSession.TryPauseAsync(), 1500);
                    else if (normCmd == "play")
                        ok = WinRtHelper.WaitOp(targetSession.TryPlayAsync(), 1500);

                    if (ok)
                    {
                        detail = (normTarget == "spotify" ? "Spotify" : "YouTube") + ": " + normCmd;
                        return true;
                    }
                }
                catch { }
            }

            int appCmd = NativeMethods.APPCOMMAND_MEDIA_PLAY_PAUSE;
            if (normCmd == "next") appCmd = NativeMethods.APPCOMMAND_MEDIA_NEXTTRACK;
            else if (normCmd == "prev") appCmd = NativeMethods.APPCOMMAND_MEDIA_PREVIOUSTRACK;

            if (normTarget == "spotify")
            {
                string spTitle;
                IntPtr hwnd = FindSpotifyHwnd(out spTitle);
                if (hwnd != IntPtr.Zero)
                {
                    NativeMethods.SendMessage(hwnd, NativeMethods.WM_APPCOMMAND, hwnd, (IntPtr)(appCmd << 16));
                    detail = "Spotify (janela): " + normCmd;
                    return true;
                }
                detail = "Spotify nao esta aberto";
                return false;
            }
            else
            {
                IntPtr ytHwnd;
                string ytTitle;
                if (HasYouTubeWindowOpen(out ytHwnd, out ytTitle))
                {
                    NativeMethods.SendMessage(ytHwnd, NativeMethods.WM_APPCOMMAND, ytHwnd, (IntPtr)(appCmd << 16));
                    detail = "YouTube (janela): " + normCmd;
                    return true;
                }
                detail = "Nenhuma aba do YouTube aberta";
                return false;
            }
        }
    }

    internal sealed class AntigravityBridge
    {
        public sealed class PendingApproval
        {
            public string Id;
            public string ToolName;
            public string Summary;
            public string RawArgs;
            public string CreatedAt;
            public ManualResetEvent WaitHandle;
            public string Decision;
        }

        public sealed class AlertItem
        {
            public string Id;
            public string Source;
            public string AppName;
            public bool IsAntigravity;
            public string Title;
            public string Body;
            public string Time;
            public uint ToastId;
        }

        private readonly object _lock = new object();
        private PendingApproval _currentApproval;
        private readonly List<AlertItem> _alerts = new List<AlertItem>();
        private readonly HashSet<uint> _seenToastIds = new HashSet<uint>();
        private readonly HashSet<uint> _dismissedToastIds = new HashSet<uint>();
        private UserNotificationListener _toastListener;
        private bool _toastListenerInitTried;
        private bool _toastInitialSeedDone;
        public readonly string AuthToken;

        public AntigravityBridge(string baseDir)
        {
            byte[] buf = new byte[16];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(buf);
            }
            AuthToken = BitConverter.ToString(buf).Replace("-", "").ToLowerInvariant();
            try
            {
                File.WriteAllText(Path.Combine(baseDir, "ag_token.txt"), AuthToken, Encoding.ASCII);
            }
            catch { }
        }

        public bool ValidateToken(string token)
        {
            return !string.IsNullOrEmpty(token) && string.Equals(token, AuthToken, StringComparison.Ordinal);
        }

        public string WaitForApproval(string toolName, string summary, string rawArgs, bool tabletOnline)
        {
            if (!tabletOnline)
            {
                return "ask";
            }

            PendingApproval item = new PendingApproval();
            item.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
            item.ToolName = toolName ?? "tool";
            item.Summary = summary ?? "";
            item.RawArgs = rawArgs ?? "";
            item.CreatedAt = DateTime.Now.ToString("HH:mm:ss");
            item.WaitHandle = new ManualResetEvent(false);
            item.Decision = "ask";

            lock (_lock)
            {
                if (_currentApproval != null)
                {
                    _currentApproval.Decision = "ask";
                    _currentApproval.WaitHandle.Set();
                }
                _currentApproval = item;
            }

            bool signaled = item.WaitHandle.WaitOne(24000);
            lock (_lock)
            {
                if (_currentApproval == item)
                {
                    _currentApproval = null;
                }
            }
            return signaled ? item.Decision : "ask";
        }

        public bool RespondApproval(string id, string decision)
        {
            string norm = (decision ?? "").Trim().ToLowerInvariant();
            if (norm != "allow" && norm != "deny" && norm != "ask") return false;

            lock (_lock)
            {
                if (_currentApproval == null) return false;
                if (!string.IsNullOrEmpty(id) && _currentApproval.Id != id) return false;
                _currentApproval.Decision = norm;
                _currentApproval.WaitHandle.Set();
                return true;
            }
        }

        public void AddHookAlert(string title, string body)
        {
            lock (_lock)
            {
                _alerts.Insert(0, new AlertItem
                {
                    Id = "hk_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                    Source = "hook",
                    AppName = "Antigravity",
                    IsAntigravity = true,
                    Title = title ?? "Antigravity",
                    Body = body ?? "",
                    Time = DateTime.Now.ToString("HH:mm:ss"),
                    ToastId = 0
                });
                if (_alerts.Count > 10) _alerts.RemoveRange(10, _alerts.Count - 10);
            }
        }

        public void PollWindowsToasts()
        {
            try
            {
                if (!_toastListenerInitTried)
                {
                    _toastListenerInitTried = true;
                    UserNotificationListener listener = UserNotificationListener.Current;
                    UserNotificationListenerAccessStatus status = WinRtHelper.WaitOp(listener.RequestAccessAsync(), 2000);
                    if (status == UserNotificationListenerAccessStatus.Allowed)
                    {
                        _toastListener = listener;
                    }
                }
                if (_toastListener == null) return;

                IReadOnlyList<UserNotification> notifs = WinRtHelper.WaitOp(_toastListener.GetNotificationsAsync(NotificationKinds.Toast), 1500);
                bool firstSeed;
                lock (_lock)
                {
                    firstSeed = !_toastInitialSeedDone;
                    _toastInitialSeedDone = true;
                }

                for (int i = 0; i < notifs.Count; i++)
                {
                    UserNotification n = notifs[i];
                    lock (_lock)
                    {
                        if (_seenToastIds.Contains(n.Id) || _dismissedToastIds.Contains(n.Id)) continue;
                        if (firstSeed)
                        {
                            _seenToastIds.Add(n.Id);
                            continue;
                        }
                    }

                    string appId = n.AppInfo != null ? (n.AppInfo.AppUserModelId ?? "") : "";
                    string appName = (n.AppInfo != null && n.AppInfo.DisplayInfo != null) ? (n.AppInfo.DisplayInfo.DisplayName ?? appId) : appId;

                    List<string> texts = new List<string>();
                    try
                    {
                        NotificationBinding binding = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
                        if (binding != null)
                        {
                            IReadOnlyList<AdaptiveNotificationText> elems = binding.GetTextElements();
                            for (int t = 0; t < elems.Count; t++)
                            {
                                if (!string.IsNullOrEmpty(elems[t].Text)) texts.Add(elems[t].Text);
                            }
                        }
                    }
                    catch { }

                    string joined = string.Join(" — ", texts.ToArray());
                    bool isAntigravity = appId.IndexOf("antigravity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         appName.IndexOf("antigravity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         joined.IndexOf("antigravity", StringComparison.OrdinalIgnoreCase) >= 0;

                    lock (_lock)
                    {
                        _seenToastIds.Add(n.Id);
                        string title = texts.Count > 0 ? texts[0] : (string.IsNullOrEmpty(appName) ? "Notificação do PC" : appName);
                        string body = texts.Count > 1 ? string.Join("\n", texts.GetRange(1, texts.Count - 1).ToArray()) : joined;
                        _alerts.Insert(0, new AlertItem
                        {
                            Id = "toast_" + n.Id,
                            Source = "toast",
                            AppName = string.IsNullOrEmpty(appName) ? "Windows" : appName,
                            IsAntigravity = isAntigravity,
                            Title = title,
                            Body = body,
                            Time = DateTime.Now.ToString("HH:mm:ss"),
                            ToastId = n.Id
                        });
                        if (_alerts.Count > 10) _alerts.RemoveRange(10, _alerts.Count - 10);
                    }
                }
            }
            catch { }
        }

        public bool DismissAlert(string id)
        {
            uint toastToRemove = 0;
            lock (_lock)
            {
                for (int i = _alerts.Count - 1; i >= 0; i--)
                {
                    if (_alerts[i].Id == id || string.IsNullOrEmpty(id))
                    {
                        if (_alerts[i].ToastId > 0)
                        {
                            toastToRemove = _alerts[i].ToastId;
                            _dismissedToastIds.Add(toastToRemove);
                        }
                        _alerts.RemoveAt(i);
                        if (!string.IsNullOrEmpty(id)) break;
                    }
                }
            }
            if (toastToRemove > 0 && _toastListener != null)
            {
                try { _toastListener.RemoveNotification(toastToRemove); } catch { }
            }
            return true;
        }

        public static bool FocusAntigravityWindow()
        {
            Process[] procs = Process.GetProcessesByName("Antigravity IDE");
            for (int i = 0; i < procs.Length; i++)
            {
                IntPtr hWnd = procs[i].MainWindowHandle;
                if (hWnd != IntPtr.Zero)
                {
                    if (NativeMethods.IsIconic(hWnd))
                    {
                        NativeMethods.ShowWindow(hWnd, NativeMethods.SW_RESTORE);
                    }
                    return NativeMethods.SetForegroundWindow(hWnd);
                }
            }
            return false;
        }

        public void FillState(Dictionary<string, object> payload)
        {
            lock (_lock)
            {
                if (_currentApproval != null)
                {
                    payload["agPending"] = new Dictionary<string, object>
                    {
                        { "id", _currentApproval.Id },
                        { "tool", _currentApproval.ToolName },
                        { "summary", _currentApproval.Summary },
                        { "args", _currentApproval.RawArgs },
                        { "time", _currentApproval.CreatedAt }
                    };
                }
                else
                {
                    payload["agPending"] = null;
                }

                List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
                for (int i = 0; i < _alerts.Count; i++)
                {
                    list.Add(new Dictionary<string, object>
                    {
                        { "id", _alerts[i].Id },
                        { "source", _alerts[i].Source },
                        { "app", _alerts[i].AppName ?? "Windows" },
                        { "isAg", _alerts[i].IsAntigravity },
                        { "title", _alerts[i].Title },
                        { "body", _alerts[i].Body },
                        { "time", _alerts[i].Time }
                    });
                }
                payload["agAlerts"] = list;
            }
        }
    }

    internal sealed class WeatherMonitor
    {
        private readonly object _lock = new object();
        private Dictionary<string, object> _cachedWeather;
        private Timer _timer;

        public WeatherMonitor()
        {
            _cachedWeather = new Dictionary<string, object>
            {
                { "ok", false },
                { "city", "Carregando..." },
                { "temp", "--" },
                { "humidity", "--" },
                { "desc", "Aguardando" },
                { "icon", "cloud" },
                { "days", new List<Dictionary<string, object>>() }
            };
            _timer = new Timer(RefreshCallback, null, 400, 900000);
        }

        private void RefreshCallback(object state)
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                JavaScriptSerializer js = new JavaScriptSerializer();

                string locJson = HttpGet("http://ip-api.com/json/?fields=status,city,regionName,lat,lon", 6000);
                Dictionary<string, object> loc = js.Deserialize<Dictionary<string, object>>(locJson);
                if (loc == null || !loc.ContainsKey("lat") || !loc.ContainsKey("lon")) return;

                string city = loc.ContainsKey("city") && loc["city"] != null ? loc["city"].ToString() : "Local";
                double lat = Convert.ToDouble(loc["lat"], CultureInfo.InvariantCulture);
                double lon = Convert.ToDouble(loc["lon"], CultureInfo.InvariantCulture);

                string wUrl = string.Format(
                    CultureInfo.InvariantCulture,
                    "https://api.open-meteo.com/v1/forecast?latitude={0:F4}&longitude={1:F4}&current=temperature_2m,relative_humidity_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=5",
                    lat, lon);

                string wJson = HttpGet(wUrl, 8000);
                Dictionary<string, object> w = js.Deserialize<Dictionary<string, object>>(wJson);
                if (w == null || !w.ContainsKey("current") || !w.ContainsKey("daily")) return;

                Dictionary<string, object> cur = w["current"] as Dictionary<string, object>;
                Dictionary<string, object> daily = w["daily"] as Dictionary<string, object>;
                if (cur == null || daily == null) return;

                int curTemp = (int)Math.Round(Convert.ToDouble(cur["temperature_2m"], CultureInfo.InvariantCulture));
                int curHum = (int)Math.Round(Convert.ToDouble(cur["relative_humidity_2m"], CultureInfo.InvariantCulture));
                int curCode = Convert.ToInt32(cur["weather_code"], CultureInfo.InvariantCulture);
                string curDesc;
                string curIcon;
                DescribeCode(curCode, out curDesc, out curIcon);

                ArrayList times = daily["time"] as ArrayList;
                ArrayList codes = daily["weather_code"] as ArrayList;
                ArrayList maxs = daily["temperature_2m_max"] as ArrayList;
                ArrayList mins = daily["temperature_2m_min"] as ArrayList;

                List<Dictionary<string, object>> dayList = new List<Dictionary<string, object>>();
                if (times != null && codes != null && maxs != null && mins != null)
                {
                    int count = Math.Min(times.Count, Math.Min(codes.Count, Math.Min(maxs.Count, mins.Count)));
                    for (int i = 1; i < count && dayList.Count < 4; i++)
                    {
                        DateTime dt = DateTime.ParseExact(times[i].ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                        int dc = Convert.ToInt32(codes[i], CultureInfo.InvariantCulture);
                        string dd, di;
                        DescribeCode(dc, out dd, out di);
                        int tMin = (int)Math.Round(Convert.ToDouble(mins[i], CultureInfo.InvariantCulture));
                        int tMax = (int)Math.Round(Convert.ToDouble(maxs[i], CultureInfo.InvariantCulture));
                        dayList.Add(new Dictionary<string, object>
                        {
                            { "day", DayShortPt(dt.DayOfWeek) },
                            { "min", tMin },
                            { "max", tMax },
                            { "icon", di },
                            { "desc", dd }
                        });
                    }
                }

                int todayMin = curTemp;
                int todayMax = curTemp;
                if (maxs != null && mins != null && maxs.Count > 0 && mins.Count > 0)
                {
                    todayMin = (int)Math.Round(Convert.ToDouble(mins[0], CultureInfo.InvariantCulture));
                    todayMax = (int)Math.Round(Convert.ToDouble(maxs[0], CultureInfo.InvariantCulture));
                }

                Dictionary<string, object> next = new Dictionary<string, object>
                {
                    { "ok", true },
                    { "city", city },
                    { "temp", curTemp },
                    { "min", todayMin },
                    { "max", todayMax },
                    { "humidity", curHum },
                    { "desc", curDesc },
                    { "icon", curIcon },
                    { "days", dayList }
                };

                lock (_lock)
                {
                    _cachedWeather = next;
                }
            }
            catch { }
        }

        private static string DayShortPt(DayOfWeek dow)
        {
            switch (dow)
            {
                case DayOfWeek.Sunday: return "Dom";
                case DayOfWeek.Monday: return "Seg";
                case DayOfWeek.Tuesday: return "Ter";
                case DayOfWeek.Wednesday: return "Qua";
                case DayOfWeek.Thursday: return "Qui";
                case DayOfWeek.Friday: return "Sex";
                default: return "Sáb";
            }
        }

        private static void DescribeCode(int code, out string desc, out string icon)
        {
            if (code == 0) { desc = "Céu limpo"; icon = "sun"; }
            else if (code == 1 || code == 2) { desc = "Parcial. nublado"; icon = "partly"; }
            else if (code == 3 || code == 45 || code == 48) { desc = "Nublado"; icon = "cloud"; }
            else if ((code >= 51 && code <= 67) || (code >= 80 && code <= 82)) { desc = "Chuva"; icon = "rain"; }
            else if (code >= 95) { desc = "Tempestade"; icon = "storm"; }
            else { desc = "Nublado"; icon = "cloud"; }
        }

        private static string HttpGet(string url, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.UserAgent = "PhoneBoxGT7304/1.0";
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        public Dictionary<string, object> GetSnapshot()
        {
            lock (_lock)
            {
                return _cachedWeather;
            }
        }
    }

    internal sealed class AiQuotaMonitor
    {
        private readonly object _lock = new object();
        private string _json = "{\"ok\":false,\"items\":[],\"error\":\"Aguardando primeira leitura\"}";
        private DateTime _lastRunUtc = DateTime.MinValue;
        private bool _running;
        private readonly string _agyPath;
        private Timer _timer;

        public AiQuotaMonitor()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "bin", "agy.exe");
            _agyPath = File.Exists(p) ? p : null;
            _timer = new Timer(delegate { Refresh(); }, null, 3000, 300000);
        }

        public string GetJson(bool force)
        {
            bool start = false;
            lock (_lock)
            {
                if (force && !_running && (DateTime.UtcNow - _lastRunUtc).TotalSeconds > 60) start = true;
            }
            if (start) ThreadPool.QueueUserWorkItem(delegate { Refresh(); });
            lock (_lock) { return _json; }
        }

        private void SetError(string msg)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            lock (_lock)
            {
                _json = js.Serialize(new Dictionary<string, object> { { "ok", false }, { "items", new object[0] }, { "error", msg } });
            }
        }

        private void Refresh()
        {
            lock (_lock)
            {
                if (_running) return;
                _running = true;
                _lastRunUtc = DateTime.UtcNow;
            }
            try
            {
                if (_agyPath == null) { SetError("agy.exe nao encontrado"); return; }
                ProcessStartInfo psi = new ProcessStartInfo(_agyPath, "-p \"/usage\" --output-format json");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                string output = null;
                using (Process p = Process.Start(psi))
                {
                    Thread reader = new Thread(delegate () { try { output = p.StandardOutput.ReadToEnd(); } catch { } });
                    reader.IsBackground = true;
                    reader.Start();
                    Thread errReader = new Thread(delegate () { try { p.StandardError.ReadToEnd(); } catch { } });
                    errReader.IsBackground = true;
                    errReader.Start();
                    if (!reader.Join(45000))
                    {
                        try { p.Kill(); } catch { }
                        SetError("Tempo esgotado ao consultar /usage");
                        return;
                    }
                }
                if (string.IsNullOrEmpty(output)) { SetError("Sem resposta do agy"); return; }
                int brace = output.IndexOf('{');
                if (brace < 0) { SetError("Resposta invalida do agy"); return; }
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                Dictionary<string, object> root = js.DeserializeObject(output.Substring(brace)) as Dictionary<string, object>;
                Dictionary<string, object> cmd = root != null && root.ContainsKey("command") ? root["command"] as Dictionary<string, object> : null;
                Dictionary<string, object> data = cmd != null && cmd.ContainsKey("data") ? cmd["data"] as Dictionary<string, object> : null;
                IEnumerable groups = data != null && data.ContainsKey("groups") ? data["groups"] as IEnumerable : null;
                if (groups == null) { SetError("Sem dados de uso (faca login no agy)"); return; }

                List<Dictionary<string, object>> items = new List<Dictionary<string, object>>();
                foreach (object g in groups)
                {
                    Dictionary<string, object> gd = g as Dictionary<string, object>;
                    if (gd == null) continue;
                    string gname = gd.ContainsKey("name") ? Convert.ToString(gd["name"]) : "";
                    bool gemini = gname.IndexOf("Gemini", StringComparison.OrdinalIgnoreCase) >= 0;
                    IEnumerable buckets = gd.ContainsKey("buckets") ? gd["buckets"] as IEnumerable : null;
                    if (buckets == null) continue;
                    foreach (object b in buckets)
                    {
                        Dictionary<string, object> bd = b as Dictionary<string, object>;
                        if (bd == null) continue;
                        string window = bd.ContainsKey("window") ? Convert.ToString(bd["window"]) : "";
                        double frac = bd.ContainsKey("remaining_fraction") ? Convert.ToDouble(bd["remaining_fraction"], CultureInfo.InvariantCulture) : 0;
                        long resetMs = 0;
                        if (bd.ContainsKey("reset_time"))
                        {
                            DateTime rt;
                            if (DateTime.TryParse(Convert.ToString(bd["reset_time"]), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out rt))
                                resetMs = (long)(rt - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
                        }
                        string winLabel = window == "5h" ? "5 horas" : (window == "weekly" ? "Semanal" : window);
                        string color = gemini ? (window == "5h" ? "#38bdf8" : "#2dd4bf") : (window == "5h" ? "#f97316" : "#ef4444");
                        items.Add(new Dictionary<string, object>
                        {
                            { "label", winLabel + " (" + (gemini ? "Gemini" : "Claude/GPT") + ")" },
                            { "pct", (int)Math.Round(frac * 100.0) },
                            { "resetMs", resetMs },
                            { "color", color }
                        });
                    }
                }
                string json = js.Serialize(new Dictionary<string, object>
                {
                    { "ok", items.Count > 0 },
                    { "items", items },
                    { "updated", DateTime.Now.ToString("HH:mm:ss") }
                });
                lock (_lock) { _json = json; }
            }
            catch (Exception ex)
            {
                SetError("Erro: " + ex.Message);
            }
            finally
            {
                lock (_lock) { _running = false; }
            }
        }
    }

    internal sealed class ProcessSampler
    {
        private readonly object _lock = new object();
        private Dictionary<int, TimeSpan> _prevCpu = new Dictionary<int, TimeSpan>();
        private DateTime _prevSampleUtc = DateTime.MinValue;
        private readonly int _cores = Math.Max(1, Environment.ProcessorCount);

        public List<Dictionary<string, object>> GetTopProcesses(string sortBy)
        {
            Dictionary<string, double> cpuByName = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, double> memByName = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> countByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, TimeSpan> nextCpu = new Dictionary<int, TimeSpan>();

            DateTime nowUtc = DateTime.UtcNow;
            double elapsedMs;
            Dictionary<int, TimeSpan> prev;
            lock (_lock)
            {
                elapsedMs = _prevSampleUtc == DateTime.MinValue ? 0 : (nowUtc - _prevSampleUtc).TotalMilliseconds;
                prev = _prevCpu;
            }

            Process[] procs = Process.GetProcesses();
            for (int i = 0; i < procs.Length; i++)
            {
                Process p = procs[i];
                try
                {
                    string name = p.ProcessName;
                    if (string.IsNullOrEmpty(name) || string.Equals(name, "Idle", StringComparison.OrdinalIgnoreCase)) continue;
                    double memMb = p.WorkingSet64 / (1024.0 * 1024.0);
                    double cpuPct = 0;
                    try
                    {
                        TimeSpan tot = p.TotalProcessorTime;
                        nextCpu[p.Id] = tot;
                        TimeSpan oldTot;
                        if (elapsedMs > 100 && prev.TryGetValue(p.Id, out oldTot))
                        {
                            double deltaMs = (tot - oldTot).TotalMilliseconds;
                            if (deltaMs > 0) cpuPct = (deltaMs / (elapsedMs * _cores)) * 100.0;
                        }
                    }
                    catch { }

                    double cPrev;
                    cpuByName.TryGetValue(name, out cPrev);
                    cpuByName[name] = cPrev + cpuPct;

                    double mPrev;
                    memByName.TryGetValue(name, out mPrev);
                    memByName[name] = mPrev + memMb;

                    int nPrev;
                    countByName.TryGetValue(name, out nPrev);
                    countByName[name] = nPrev + 1;
                }
                catch { }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }

            lock (_lock)
            {
                _prevCpu = nextCpu;
                _prevSampleUtc = nowUtc;
            }

            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            foreach (KeyValuePair<string, double> kv in memByName)
            {
                string name = kv.Key;
                double cpu = Math.Round(cpuByName[name], 1);
                double mem = Math.Round(kv.Value, 0);
                int cnt = countByName[name];
                list.Add(new Dictionary<string, object>
                {
                    { "name", name },
                    { "cpu", cpu },
                    { "memMb", mem },
                    { "count", cnt }
                });
            }

            bool byRam = string.Equals(sortBy, "ram", StringComparison.OrdinalIgnoreCase);
            list.Sort(delegate(Dictionary<string, object> a, Dictionary<string, object> b)
            {
                if (byRam)
                {
                    int cmp = Convert.ToDouble(b["memMb"]).CompareTo(Convert.ToDouble(a["memMb"]));
                    return cmp != 0 ? cmp : Convert.ToDouble(b["cpu"]).CompareTo(Convert.ToDouble(a["cpu"]));
                }
                int cmpCpu = Convert.ToDouble(b["cpu"]).CompareTo(Convert.ToDouble(a["cpu"]));
                return cmpCpu != 0 ? cmpCpu : Convert.ToDouble(b["memMb"]).CompareTo(Convert.ToDouble(a["memMb"]));
            });

            if (list.Count > 12) list.RemoveRange(12, list.Count - 12);
            return list;
        }
    }

    internal sealed class TelemetryMonitor
    {
        private readonly object _lock = new object();
        private readonly MediaController _media;
        private readonly AntigravityBridge _ag;
        private readonly WeatherMonitor _weather;
        private PerformanceCounter _cpuCounter;
        private long _prevBytesRx;
        private long _prevBytesTx;
        private DateTime _prevSampleTime;
        private string _cachedJson = "{}";
        private readonly Queue<Dictionary<string, object>> _history = new Queue<Dictionary<string, object>>();
        private Timer _timer;
        private DateTime _lastTabletPollUtc = DateTime.MinValue;
        private readonly string _cpuName;
        private readonly string _nvidiaSmiPath;
        private DateTime _lastPingUtc = DateTime.MinValue;
        private readonly Queue<int> _pingSamples = new Queue<int>();
        private int _pingMs = -1;
        private int _pingLossPct = 0;
        private DateTime _lastGpuUtc = DateTime.MinValue;
        private string _gpuName = "Integrada / N/D";
        private int _gpuPct = 0;
        private double _gpuVramUsedGb = 0;
        private double _gpuVramTotalGb = 0;
        private int _gpuTemp = 0;
        private bool _gpuAvailable = false;

        public TelemetryMonitor(MediaController media, AntigravityBridge ag, WeatherMonitor weather)
        {
            _media = media;
            _ag = ag;
            _weather = weather;
            _cpuName = ReadCpuName();
            _nvidiaSmiPath = FindNvidiaSmi();
            SampleNetwork(out _prevBytesRx, out _prevBytesTx);
            _prevSampleTime = DateTime.UtcNow;
            UpdateSnapshot(null);
            _timer = new Timer(InitAndTick, null, 250, 1200);
        }

        private static string ReadCpuName()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("ProcessorNameString");
                        if (val != null) return val.ToString().Trim();
                    }
                }
            }
            catch { }
            return Environment.ProcessorCount + " cores";
        }

        private static string FindNvidiaSmi()
        {
            string[] candidates = new[]
            {
                @"C:\Windows\System32\nvidia-smi.exe",
                @"C:\Program Files\NVIDIA Corporation\NVSMI\nvidia-smi.exe"
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i])) return candidates[i];
            }
            return null;
        }

        private void SamplePingIfDue()
        {
            if ((DateTime.UtcNow - _lastPingUtc).TotalSeconds < 5.0) return;
            _lastPingUtc = DateTime.UtcNow;
            try
            {
                using (Ping p = new Ping())
                {
                    PingReply rep = p.Send("1.1.1.1", 1200);
                    int val = (rep != null && rep.Status == IPStatus.Success) ? (int)rep.RoundtripTime : -1;
                    _pingSamples.Enqueue(val);
                    while (_pingSamples.Count > 24) _pingSamples.Dequeue();
                    int ok = 0;
                    foreach (int s in _pingSamples) if (s >= 0) ok++;
                    _pingMs = val;
                    _pingLossPct = _pingSamples.Count > 0 ? (int)Math.Round(100.0 * (_pingSamples.Count - ok) / _pingSamples.Count) : 0;
                }
            }
            catch { }
        }

        private void SampleGpuIfDue()
        {
            if (string.IsNullOrEmpty(_nvidiaSmiPath)) return;
            if ((DateTime.UtcNow - _lastGpuUtc).TotalSeconds < 2.5) return;
            _lastGpuUtc = DateTime.UtcNow;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(_nvidiaSmiPath, "--query-gpu=name,utilization.gpu,memory.used,memory.total,temperature.gpu --format=csv,noheader,nounits");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                using (Process p = Process.Start(psi))
                {
                    string line = p.StandardOutput.ReadLine();
                    p.WaitForExit(1200);
                    if (!string.IsNullOrEmpty(line))
                    {
                        string[] parts = line.Split(',');
                        if (parts.Length >= 5)
                        {
                            _gpuName = parts[0].Trim();
                            int util;
                            if (int.TryParse(parts[1].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out util)) _gpuPct = util;
                            double usedMb, totMb;
                            if (double.TryParse(parts[2].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out usedMb)) _gpuVramUsedGb = Math.Round(usedMb / 1024.0, 2);
                            if (double.TryParse(parts[3].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out totMb)) _gpuVramTotalGb = Math.Round(totMb / 1024.0, 1);
                            int temp;
                            if (int.TryParse(parts[4].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out temp)) _gpuTemp = temp;
                            _gpuAvailable = true;
                        }
                    }
                }
            }
            catch { }
        }

        public void MarkTabletPoll()
        {
            lock (_lock)
            {
                _lastTabletPollUtc = DateTime.UtcNow;
            }
        }

        public bool IsTabletOnline()
        {
            lock (_lock)
            {
                return (DateTime.UtcNow - _lastTabletPollUtc).TotalSeconds <= 12.0;
            }
        }

        private void InitAndTick(object state)
        {
            if (_cpuCounter == null)
            {
                try
                {
                    PerformanceCounter pc = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                    pc.NextValue();
                    _cpuCounter = pc;
                    Thread.Sleep(150);
                }
                catch
                {
                    _cpuCounter = null;
                }
            }
            _ag.PollWindowsToasts();
            SamplePingIfDue();
            SampleGpuIfDue();
            UpdateSnapshot(state);
        }

        private static void SampleNetwork(out long rx, out long tx)
        {
            rx = 0;
            tx = 0;
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    IPv4InterfaceStatistics st = nic.GetIPv4Statistics();
                    rx += st.BytesReceived;
                    tx += st.BytesSent;
                }
            }
            catch { }
        }

        private void UpdateSnapshot(object state)
        {
            int cpuPct = 0;
            if (_cpuCounter != null)
            {
                try { cpuPct = (int)Math.Round(Math.Max(0f, Math.Min(100f, _cpuCounter.NextValue()))); }
                catch { cpuPct = 0; }
            }

            NativeMethods.MEMORYSTATUSEX mem = new NativeMethods.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
            int ramPct = 0;
            double ramUsedGb = 0;
            double ramTotalGb = 0;
            if (NativeMethods.GlobalMemoryStatusEx(ref mem))
            {
                ramPct = (int)mem.dwMemoryLoad;
                ramTotalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                ramUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
            }

            int diskPct = 0;
            double diskFreeGb = 0;
            double diskTotalGb = 0;
            List<Dictionary<string, object>> disksList = new List<Dictionary<string, object>>();
            try
            {
                string sysRoot = Path.GetPathRoot(Environment.SystemDirectory);
                DriveInfo[] allDrives = DriveInfo.GetDrives();
                for (int i = 0; i < allDrives.Length; i++)
                {
                    DriveInfo d = allDrives[i];
                    if (d.DriveType != DriveType.Fixed || !d.IsReady || d.TotalSize <= 0) continue;
                    double totGb = d.TotalSize / (1024.0 * 1024.0 * 1024.0);
                    double freeGb = d.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    int pct = (int)Math.Round(((d.TotalSize - d.AvailableFreeSpace) * 100.0) / d.TotalSize);
                    disksList.Add(new Dictionary<string, object>
                    {
                        { "name", d.Name.TrimEnd('\\') },
                        { "pct", pct },
                        { "freeGb", Math.Round(freeGb, 0) },
                        { "totalGb", Math.Round(totGb, 0) }
                    });
                    if (string.Equals(d.Name, sysRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        diskTotalGb = totGb;
                        diskFreeGb = freeGb;
                        diskPct = pct;
                    }
                }
            }
            catch { }

            long rxNow, txNow;
            SampleNetwork(out rxNow, out txNow);
            DateTime nowUtc = DateTime.UtcNow;
            double elapsed = (nowUtc - _prevSampleTime).TotalSeconds;
            double downKbps = 0;
            double upKbps = 0;
            if (elapsed > 0.2)
            {
                if (rxNow >= _prevBytesRx) downKbps = (rxNow - _prevBytesRx) / 1024.0 / elapsed;
                if (txNow >= _prevBytesTx) upKbps = (txNow - _prevBytesTx) / 1024.0 / elapsed;
                _prevBytesRx = rxNow;
                _prevBytesTx = txNow;
                _prevSampleTime = nowUtc;
            }

            int downInt = (int)Math.Round(downKbps);
            int upInt = (int)Math.Round(upKbps);

            List<Dictionary<string, object>> histSnapshot;
            lock (_lock)
            {
                _history.Enqueue(new Dictionary<string, object>
                {
                    { "cpu", cpuPct },
                    { "gpu", _gpuPct },
                    { "ram", ramPct },
                    { "disk", diskPct },
                    { "down", downInt },
                    { "up", upInt }
                });
                while (_history.Count > 30) _history.Dequeue();
                histSnapshot = new List<Dictionary<string, object>>(_history);
            }

            ulong uptimeMs = NativeMethods.GetTickCount64();
            TimeSpan up = TimeSpan.FromMilliseconds(uptimeMs);
            string uptimeStr = up.Days > 0
                ? string.Format("{0}d {1}h {2}m", up.Days, up.Hours, up.Minutes)
                : string.Format("{0}h {1}m", up.Hours, up.Minutes);

            int volPct;
            bool muted;
            VolumeController.GetVolume(out volPct, out muted);

            DateTime localNow = DateTime.Now;
            CultureInfo ptBr = CultureInfo.GetCultureInfo("pt-BR");
            string dateFull = ptBr.TextInfo.ToTitleCase(localNow.ToString("dddd, d 'de' MMMM", ptBr));
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["cpu"] = cpuPct;
            payload["cpuName"] = _cpuName;
            payload["ramPct"] = ramPct;
            payload["ramUsedGb"] = Math.Round(ramUsedGb, 1);
            payload["ramTotalGb"] = Math.Round(ramTotalGb, 1);
            payload["diskPct"] = diskPct;
            payload["diskFreeGb"] = Math.Round(diskFreeGb, 0);
            payload["diskTotalGb"] = Math.Round(diskTotalGb, 0);
            payload["disks"] = disksList;
            payload["netDownKbps"] = downInt;
            payload["netUpKbps"] = upInt;
            payload["pingMs"] = _pingMs;
            payload["pingLossPct"] = _pingLossPct;
            payload["gpu"] = new Dictionary<string, object>
            {
                { "available", _gpuAvailable },
                { "name", _gpuName },
                { "pct", _gpuPct },
                { "vramUsedGb", _gpuVramUsedGb },
                { "vramTotalGb", _gpuVramTotalGb },
                { "temp", _gpuTemp }
            };
            payload["vol"] = volPct;
            payload["muted"] = muted;
            payload["host"] = Environment.MachineName;
            payload["time"] = localNow.ToString("HH:mm:ss");
            payload["date"] = localNow.ToString("dd/MM/yyyy");
            payload["dateFull"] = dateFull;
            payload["uptime"] = uptimeStr;
            payload["history"] = histSnapshot;
            payload["media"] = _media.GetMediaSnapshot();
            payload["weather"] = _weather.GetSnapshot();
            _ag.FillState(payload);

            JavaScriptSerializer js = new JavaScriptSerializer();
            string serialized = js.Serialize(payload);
            lock (_lock)
            {
                _cachedJson = serialized;
            }
        }

        public string GetJson()
        {
            lock (_lock)
            {
                return _cachedJson;
            }
        }
    }

    internal sealed class ServerApp
    {
        private readonly string _baseDir;
        private readonly string _configPath;
        private readonly string _uiDir;
        private readonly int _port;
        private readonly MediaController _media;
        private readonly AntigravityBridge _ag;
        private readonly WeatherMonitor _weather;
        private readonly TelemetryMonitor _telemetry;
        private readonly ProcessSampler _procs = new ProcessSampler();
        private readonly AiQuotaMonitor _quota = new AiQuotaMonitor();
        private readonly object _configLock = new object();
        private string _configJson = "{}";
        private string _configVersion = "0";
        private readonly Dictionary<string, Dictionary<string, object>> _buttonIndex = new Dictionary<string, Dictionary<string, object>>();

        public ServerApp(string baseDir, int port)
        {
            _baseDir = baseDir;
            _port = port;
            _configPath = Path.Combine(baseDir, "deck_config.json");
            _uiDir = Path.Combine(baseDir, "ui");
            _media = new MediaController();
            _ag = new AntigravityBridge(baseDir);
            _weather = new WeatherMonitor();
            _telemetry = new TelemetryMonitor(_media, _ag, _weather);
            LoadConfig();
            ThreadPool.QueueUserWorkItem(delegate { string dummy; CleanTabletViaAdb(out dummy); });
        }

        private bool CleanTabletViaAdb(out string detail)
        {
            detail = "ADB indisponivel";
            try
            {
                string adbPath = null;
                string probeDir = (_baseDir ?? string.Empty).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                for (int i = 0; i < 4 && !string.IsNullOrEmpty(probeDir); i++)
                {
                    string candidate = Path.Combine(probeDir, "platform-tools", "adb.exe");
                    if (File.Exists(candidate))
                    {
                        adbPath = candidate;
                        break;
                    }
                    DirectoryInfo parent = Directory.GetParent(probeDir);
                    probeDir = parent != null ? parent.FullName : null;
                }
                if (string.IsNullOrEmpty(adbPath))
                {
                    detail = "adb.exe nao encontrado";
                    return false;
                }

                ProcessStartInfo psiCheck = new ProcessStartInfo(adbPath, "devices");
                psiCheck.UseShellExecute = false;
                psiCheck.CreateNoWindow = true;
                psiCheck.RedirectStandardOutput = true;
                using (Process p = Process.Start(psiCheck))
                {
                    string outStr = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3500);
                    if (string.IsNullOrEmpty(outStr) || outStr.IndexOf("\tdevice", StringComparison.Ordinal) < 0)
                    {
                        detail = "Tablet nao conectado no USB";
                        return false;
                    }
                }

                string cmd = "shell \"settings put global window_animation_scale 0; settings put global transition_animation_scale 0; settings put global animator_duration_scale 0; settings put global stay_on_while_plugged_in 3; am force-stop com.android.browser; am force-stop com.android.calculator2; am force-stop com.android.settings; am force-stop com.android.defcontainer; am force-stop com.android.providers.media; am force-stop com.android.inputmethod.latin; am kill-all\"";
                ProcessStartInfo psi = new ProcessStartInfo(adbPath, cmd);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p2 = Process.Start(psi))
                {
                    p2.WaitForExit(6000);
                }
                detail = "Memoria do tablet limpa via ADB";
                return true;
            }
            catch (Exception ex)
            {
                detail = "Erro ADB: " + ex.Message;
                return false;
            }
        }

        private void LoadConfig()
        {
            lock (_configLock)
            {
                string raw = File.ReadAllText(_configPath, Encoding.UTF8);
                JavaScriptSerializer js = new JavaScriptSerializer();
                Dictionary<string, object> doc = js.Deserialize<Dictionary<string, object>>(raw);

                Dictionary<string, Dictionary<string, object>> nextIndex = new Dictionary<string, Dictionary<string, object>>();
                object pagesObj;
                if (doc != null && doc.TryGetValue("pages", out pagesObj) && pagesObj is ArrayList)
                {
                    ArrayList pages = (ArrayList)pagesObj;
                    for (int p = 0; p < pages.Count; p++)
                    {
                        Dictionary<string, object> page = pages[p] as Dictionary<string, object>;
                        if (page == null) continue;
                        object btnsObj;
                        if (page.TryGetValue("buttons", out btnsObj) && btnsObj is ArrayList)
                        {
                            ArrayList btns = (ArrayList)btnsObj;
                            for (int b = 0; b < btns.Count; b++)
                            {
                                Dictionary<string, object> btn = btns[b] as Dictionary<string, object>;
                                if (btn == null) continue;
                                object idObj;
                                if (btn.TryGetValue("id", out idObj) && idObj != null)
                                {
                                    nextIndex[idObj.ToString()] = btn;
                                }
                            }
                        }
                    }
                }

                _configJson = raw;
                _configVersion = File.GetLastWriteTimeUtc(_configPath).Ticks.ToString();
                _buttonIndex.Clear();
                foreach (KeyValuePair<string, Dictionary<string, object>> kv in nextIndex)
                {
                    _buttonIndex[kv.Key] = kv.Value;
                }
            }
        }

        public void Run()
        {
            TcpListener listener = new TcpListener(IPAddress.Any, _port);
            listener.Start();
            Console.WriteLine(string.Format("[PhoneBox GT-7304] Servidor ativo na porta {0} (Ctrl+C para encerrar).", _port));

            while (true)
            {
                TcpClient client = listener.AcceptTcpClient();
                ThreadPool.QueueUserWorkItem(HandleClient, client);
            }
        }

        private void HandleClient(object state)
        {
            TcpClient client = (TcpClient)state;
            try
            {
                client.NoDelay = true;
                client.ReceiveTimeout = 28000;
                client.SendTimeout = 5000;
                IPEndPoint remoteEp = client.Client.RemoteEndPoint as IPEndPoint;
                bool isLocalhost = remoteEp != null && IPAddress.IsLoopback(remoteEp.Address);

                using (NetworkStream stream = client.GetStream())
                {
                    string requestLine;
                    Dictionary<string, string> headers;
                    byte[] bodyBytes;
                    if (!ReadHttpRequest(stream, out requestLine, out headers, out bodyBytes))
                    {
                        return;
                    }

                    string[] reqParts = requestLine.Split(' ');
                    if (reqParts.Length < 2)
                    {
                        WriteResponse(stream, 400, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Bad Request"));
                        return;
                    }

                    string method = reqParts[0].ToUpperInvariant();
                    string rawTarget = reqParts[1];
                    string path = rawTarget;
                    string query = "";
                    int qIdx = rawTarget.IndexOf('?');
                    if (qIdx >= 0)
                    {
                        path = rawTarget.Substring(0, qIdx);
                        query = rawTarget.Substring(qIdx + 1);
                    }

                    if (!isLocalhost) Console.WriteLine("[HTTP] {0} {1} {2}", DateTime.Now.ToString("HH:mm:ss.fff"), method, path);
                    RouteRequest(stream, isLocalhost, method, path, query, bodyBytes);
                }
            }
            catch { }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private static bool ReadHttpRequest(NetworkStream stream, out string requestLine, out Dictionary<string, string> headers, out byte[] bodyBytes)
        {
            requestLine = null;
            headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bodyBytes = new byte[0];

            MemoryStream buffer = new MemoryStream();
            byte[] chunk = new byte[4096];
            int headerEnd = -1;

            while (headerEnd < 0)
            {
                int read = stream.Read(chunk, 0, chunk.Length);
                if (read <= 0) return false;
                buffer.Write(chunk, 0, read);
                byte[] current = buffer.GetBuffer();
                int len = (int)buffer.Length;
                for (int i = 0; i <= len - 4; i++)
                {
                    if (current[i] == '\r' && current[i + 1] == '\n' && current[i + 2] == '\r' && current[i + 3] == '\n')
                    {
                        headerEnd = i;
                        break;
                    }
                }
                if (len > 262144) return false;
            }

            byte[] allBytes = buffer.ToArray();
            string headerText = Encoding.ASCII.GetString(allBytes, 0, headerEnd);
            string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0) return false;

            requestLine = lines[0];
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0)
                {
                    string name = lines[i].Substring(0, colon).Trim();
                    string val = lines[i].Substring(colon + 1).Trim();
                    headers[name] = val;
                }
            }

            int contentLength = 0;
            string clVal;
            if (headers.TryGetValue("Content-Length", out clVal))
            {
                int.TryParse(clVal, out contentLength);
            }

            if (contentLength > 0 && contentLength <= 1048576)
            {
                bodyBytes = new byte[contentLength];
                int bodyStart = headerEnd + 4;
                int alreadyRead = Math.Min(contentLength, allBytes.Length - bodyStart);
                if (alreadyRead > 0)
                {
                    Buffer.BlockCopy(allBytes, bodyStart, bodyBytes, 0, alreadyRead);
                }
                int offset = alreadyRead;
                while (offset < contentLength)
                {
                    int r = stream.Read(bodyBytes, offset, contentLength - offset);
                    if (r <= 0) break;
                    offset += r;
                }
            }

            return true;
        }

        private void RouteRequest(NetworkStream stream, bool isLocalhost, string method, string path, string query, byte[] bodyBytes)
        {
            if (path == "/" || path == "/index.html")
            {
                string filePath = Path.Combine(_uiDir, "index.html");
                if (!File.Exists(filePath))
                {
                    WriteJson(stream, 404, "{\"ok\":false,\"error\":\"UI file missing\"}");
                    return;
                }
                string html = File.ReadAllText(filePath, Encoding.UTF8);
                html = html.Replace("__PB_TOKEN__", _ag.AuthToken);
                _telemetry.MarkTabletPoll();
                WriteResponse(stream, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html));
                return;
            }
            if (path == "/editor" || path == "/editor.html")
            {
                ServeFile(stream, Path.Combine(_uiDir, "editor.html"), "text/html; charset=utf-8");
                return;
            }
            if (path == "/api/ping")
            {
                WriteJson(stream, 200, "{\"ok\":true}");
                return;
            }
            if (path == "/api/stats")
            {
                if (!isLocalhost) _telemetry.MarkTabletPoll();
                else if (GetQueryParam(query, "tablet") == "1") _telemetry.MarkTabletPoll();
                WriteJson(stream, 200, _telemetry.GetJson());
                return;
            }
            if (path == "/api/ai-quotas")
            {
                WriteJson(stream, 200, _quota.GetJson(GetQueryParam(query, "refresh") == "1"));
                return;
            }
            if (path == "/api/processes")
            {
                string sortBy = GetQueryParam(query, "sort");
                JavaScriptSerializer js = new JavaScriptSerializer();
                WriteJson(stream, 200, js.Serialize(new Dictionary<string, object>
                {
                    { "ok", true },
                    { "sort", sortBy == "ram" ? "ram" : "cpu" },
                    { "items", _procs.GetTopProcesses(sortBy) }
                }));
                return;
            }
            if (path == "/api/notes")
            {
                string notesPath = Path.Combine(_baseDir, "notes.txt");
                if (method == "POST")
                {
                    string noteBody = bodyBytes != null ? Encoding.UTF8.GetString(bodyBytes) : "";
                    try { File.WriteAllText(notesPath, noteBody, Encoding.UTF8); } catch { }
                    WriteJson(stream, 200, "{\"ok\":true}");
                    return;
                }
                string txt = "";
                try { if (File.Exists(notesPath)) txt = File.ReadAllText(notesPath, Encoding.UTF8); } catch { }
                JavaScriptSerializer js = new JavaScriptSerializer();
                WriteJson(stream, 200, js.Serialize(new Dictionary<string, object> { { "ok", true }, { "text", txt } }));
                return;
            }
            if (path == "/api/media/art")
            {
                byte[] artBytes;
                string artMime;
                if (_media.GetArtwork(out artBytes, out artMime))
                {
                    WriteResponse(stream, 200, artMime, artBytes);
                }
                else
                {
                    WriteResponse(stream, 404, "text/plain", new byte[0]);
                }
                return;
            }
            if (path == "/api/tablet/clean")
            {
                string detail;
                bool ok = CleanTabletViaAdb(out detail);
                JavaScriptSerializer js = new JavaScriptSerializer();
                WriteJson(stream, 200, js.Serialize(new Dictionary<string, object>
                {
                    { "ok", ok },
                    { "detail", detail }
                }));
                return;
            }
            if (path == "/api/volume")
            {
                string muteParam = GetQueryParam(query, "mute");
                string levelParam = GetQueryParam(query, "level");
                if (muteParam == "toggle")
                {
                    VolumeController.ToggleMute();
                }
                else if (!string.IsNullOrEmpty(levelParam))
                {
                    int lvl;
                    if (int.TryParse(levelParam, out lvl))
                    {
                        VolumeController.SetVolume(lvl);
                    }
                }
                int volPct;
                bool muted;
                VolumeController.GetVolume(out volPct, out muted);
                WriteJson(stream, 200, string.Format("{{\"ok\":true,\"vol\":{0},\"muted\":{1}}}", volPct, muted ? "true" : "false"));
                return;
            }
            if (path == "/api/media")
            {
                string target = GetQueryParam(query, "target") ?? "spotify";
                string cmd = GetQueryParam(query, "cmd") ?? "toggle";
                string detail;
                bool ok = _media.ExecuteExclusive(target, cmd, out detail);
                JavaScriptSerializer js = new JavaScriptSerializer();
                WriteJson(stream, ok ? 200 : 404, js.Serialize(new Dictionary<string, object>
                {
                    { "ok", ok },
                    { "detail", detail }
                }));
                return;
            }
            if (path == "/api/ag/hook")
            {
                if (!isLocalhost)
                {
                    WriteJson(stream, 403, "{\"decision\":\"ask\",\"reason\":\"Localhost only\"}");
                    return;
                }
                HandleAgHook(stream, bodyBytes);
                return;
            }
            if (path == "/api/ag/notify")
            {
                if (!isLocalhost)
                {
                    WriteJson(stream, 403, "{\"ok\":false}");
                    return;
                }
                HandleAgNotify(stream, bodyBytes);
                return;
            }
            if (path == "/api/ag/respond")
            {
                string token = GetQueryParam(query, "token");
                if (!_ag.ValidateToken(token))
                {
                    WriteJson(stream, 403, "{\"ok\":false,\"error\":\"Invalid token\"}");
                    return;
                }
                string id = GetQueryParam(query, "id");
                string decision = GetQueryParam(query, "decision");
                bool ok = _ag.RespondApproval(id, decision);
                WriteJson(stream, ok ? 200 : 404, ok ? "{\"ok\":true}" : "{\"ok\":false}");
                return;
            }
            if (path == "/api/ag/dismiss")
            {
                string token = GetQueryParam(query, "token");
                if (!_ag.ValidateToken(token))
                {
                    WriteJson(stream, 403, "{\"ok\":false}");
                    return;
                }
                string id = GetQueryParam(query, "id");
                _ag.DismissAlert(id);
                WriteJson(stream, 200, "{\"ok\":true}");
                return;
            }
            if (path == "/api/ag/focus")
            {
                bool ok = AntigravityBridge.FocusAntigravityWindow();
                WriteJson(stream, 200, ok ? "{\"ok\":true}" : "{\"ok\":false}");
                return;
            }
            if (path == "/api/config")
            {
                if (method == "GET")
                {
                    lock (_configLock)
                    {
                        WriteJson(stream, 200, string.Format("{{\"version\":\"{0}\",\"config\":{1}}}", _configVersion, _configJson));
                    }
                    return;
                }
                if (method == "POST")
                {
                    string body = Encoding.UTF8.GetString(bodyBytes);
                    SaveAndReloadConfig(stream, body);
                    return;
                }
            }
            if (path == "/api/action")
            {
                string id = GetQueryParam(query, "id");
                string mediaTarget = GetQueryParam(query, "mediaTarget");
                if (string.IsNullOrEmpty(id) && bodyBytes.Length > 0)
                {
                    try
                    {
                        JavaScriptSerializer js = new JavaScriptSerializer();
                        Dictionary<string, object> obj = js.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bodyBytes));
                        if (obj != null && obj.ContainsKey("id") && obj["id"] != null)
                        {
                            id = obj["id"].ToString();
                        }
                    }
                    catch { }
                }
                ExecuteAction(stream, id, mediaTarget);
                return;
            }

            WriteJson(stream, 404, "{\"ok\":false,\"error\":\"Not found\"}");
        }

        private void HandleAgHook(NetworkStream stream, byte[] bodyBytes)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            string token = "";
            string toolName = "tool";
            string summary = "";
            string rawArgs = "";

            try
            {
                Dictionary<string, object> data = js.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bodyBytes));
                if (data != null)
                {
                    token = GetStr(data, "token");
                    toolName = GetStr(data, "tool");
                    summary = GetStr(data, "summary");
                    rawArgs = GetStr(data, "args");
                }
            }
            catch { }

            if (!_ag.ValidateToken(token))
            {
                WriteJson(stream, 403, "{\"decision\":\"ask\",\"reason\":\"Token invalido\"}");
                return;
            }

            string decision = _ag.WaitForApproval(toolName, summary, rawArgs, _telemetry.IsTabletOnline());
            string reason = decision == "allow"
                ? "Aceito pelo tablet PhoneBox"
                : (decision == "deny" ? "Recusado pelo tablet PhoneBox" : "Aguardando decisao no PC");

            WriteJson(stream, 200, js.Serialize(new Dictionary<string, object>
            {
                { "decision", decision },
                { "reason", reason }
            }));
        }

        private void HandleAgNotify(NetworkStream stream, byte[] bodyBytes)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            try
            {
                Dictionary<string, object> data = js.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bodyBytes));
                string token = data != null ? GetStr(data, "token") : "";
                if (!_ag.ValidateToken(token))
                {
                    WriteJson(stream, 403, "{\"ok\":false}");
                    return;
                }
                string title = GetStr(data, "title");
                string body = GetStr(data, "body");
                _ag.AddHookAlert(title, body);
                WriteJson(stream, 200, "{\"ok\":true}");
            }
            catch
            {
                WriteJson(stream, 400, "{\"ok\":false}");
            }
        }

        private void SaveAndReloadConfig(NetworkStream stream, string body)
        {
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                Dictionary<string, object> parsed = js.Deserialize<Dictionary<string, object>>(body);
                if (parsed == null || !parsed.ContainsKey("pages"))
                {
                    WriteJson(stream, 400, "{\"ok\":false,\"error\":\"Invalid config: missing pages\"}");
                    return;
                }
                lock (_configLock)
                {
                    File.WriteAllText(_configPath, body, Encoding.UTF8);
                }
                LoadConfig();
                WriteJson(stream, 200, string.Format("{{\"ok\":true,\"version\":\"{0}\"}}", _configVersion));
            }
            catch (Exception ex)
            {
                string msg = new JavaScriptSerializer().Serialize(ex.Message);
                WriteJson(stream, 400, string.Format("{{\"ok\":false,\"error\":{0}}}", msg));
            }
        }

        private void ExecuteAction(NetworkStream stream, string id, string mediaTargetOverride)
        {
            if (string.IsNullOrEmpty(id))
            {
                WriteJson(stream, 400, "{\"ok\":false,\"error\":\"Missing id\"}");
                return;
            }

            Dictionary<string, object> btn = null;
            lock (_configLock)
            {
                _buttonIndex.TryGetValue(id, out btn);
            }

            if (btn == null)
            {
                string builtinMediaKey = null;
                if (id == "play_pause") builtinMediaKey = "MEDIA_PLAY_PAUSE";
                else if (id == "prev_track") builtinMediaKey = "MEDIA_PREV";
                else if (id == "next_track") builtinMediaKey = "MEDIA_NEXT";
                if (builtinMediaKey != null)
                {
                    btn = new Dictionary<string, object>
                    {
                        { "type", "media" },
                        { "target", builtinMediaKey },
                        { "label", id }
                    };
                }
                else
                {
                    WriteJson(stream, 404, "{\"ok\":false,\"error\":\"Button not found\"}");
                    return;
                }
            }

            string type = GetStr(btn, "type").ToLowerInvariant();
            string target = GetStr(btn, "target");
            string args = GetStr(btn, "args");
            string label = GetStr(btn, "label");

            bool ok = false;
            string detail = "";

            try
            {
                if (type == "media_target")
                {
                    string chosenApp = !string.IsNullOrEmpty(mediaTargetOverride) ? mediaTargetOverride : "spotify";
                    ok = _media.ExecuteExclusive(chosenApp, target, out detail);
                }
                else if (type == "spotify" || type == "youtube")
                {
                    ok = _media.ExecuteExclusive(type, target, out detail);
                }
                else if (type == "focus_ag")
                {
                    ok = AntigravityBridge.FocusAntigravityWindow();
                    detail = ok ? "Antigravity focado" : "Janela do Antigravity nao encontrada";
                }
                else if (type == "ag_key")
                {
                    if (AntigravityBridge.FocusAntigravityWindow())
                    {
                        Thread.Sleep(90);
                    }
                    ok = KeyHelper.SendCombo(target);
                    detail = ok ? ("Antigravity: " + target) : ("Tecla invalida: " + target);
                }
                else if (type == "ag_decision")
                {
                    string decision = string.IsNullOrEmpty(target) ? "allow" : target.ToLowerInvariant();
                    ok = _ag.RespondApproval("", decision);
                    detail = ok
                        ? (decision == "allow" ? "Aprovacao aceita!" : "Aprovacao recusada!")
                        : "Nenhuma aprovacao pendente";
                }
                else if (type == "hotkey" || type == "media")
                {
                    ok = KeyHelper.SendCombo(target);
                    detail = ok ? ("Tecla enviada: " + target) : ("Tecla invalida: " + target);
                }
                else if (type == "launch")
                {
                    Exception launchErr = null;
                    Thread sta = new Thread(delegate()
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo();
                            psi.FileName = target;
                            psi.Arguments = args;
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                        }
                        catch (Exception ex)
                        {
                            launchErr = ex;
                        }
                    });
                    sta.SetApartmentState(ApartmentState.STA);
                    sta.IsBackground = true;
                    sta.Start();
                    sta.Join(2000);
                    if (launchErr != null) throw launchErr;
                    ok = true;
                    detail = "Aberto: " + target;
                }
                else if (type == "cmd")
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "cmd.exe";
                    psi.Arguments = "/c " + target;
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                    ok = true;
                    detail = "Comando executado";
                }
                else if (type == "lock")
                {
                    ok = NativeMethods.LockWorkStation();
                    detail = "PC bloqueado";
                }
                else
                {
                    detail = "Tipo desconhecido: " + type;
                }
            }
            catch (Exception ex)
            {
                ok = false;
                detail = ex.Message;
            }

            JavaScriptSerializer js = new JavaScriptSerializer();
            string res = js.Serialize(new Dictionary<string, object>
            {
                { "ok", ok },
                { "id", id },
                { "label", label },
                { "detail", detail }
            });
            Console.WriteLine(string.Format("[{0}] Acao '{1}' ({2}): {3}", DateTime.Now.ToString("HH:mm:ss"), label, id, detail));
            WriteJson(stream, ok ? 200 : 404, res);
        }

        private static string GetStr(Dictionary<string, object> dict, string key)
        {
            object val;
            return dict.TryGetValue(key, out val) && val != null ? val.ToString() : "";
        }

        private static string GetQueryParam(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return null;
            string[] pairs = query.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                int eq = pairs[i].IndexOf('=');
                if (eq > 0)
                {
                    string k = Uri.UnescapeDataString(pairs[i].Substring(0, eq));
                    if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                    {
                        return Uri.UnescapeDataString(pairs[i].Substring(eq + 1));
                    }
                }
            }
            return null;
        }

        private static void ServeFile(NetworkStream stream, string filePath, string contentType)
        {
            if (!File.Exists(filePath))
            {
                WriteJson(stream, 404, "{\"ok\":false,\"error\":\"UI file missing\"}");
                return;
            }
            byte[] data = File.ReadAllBytes(filePath);
            WriteResponse(stream, 200, contentType, data);
        }

        private static void WriteJson(NetworkStream stream, int statusCode, string json)
        {
            WriteResponse(stream, statusCode, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json));
        }

        private static void WriteResponse(NetworkStream stream, int statusCode, string contentType, byte[] body)
        {
            string statusText = statusCode == 200 ? "OK" :
                (statusCode == 400 ? "Bad Request" :
                (statusCode == 403 ? "Forbidden" :
                (statusCode == 404 ? "Not Found" : "Internal Server Error")));
            string header = string.Format(
                "HTTP/1.1 {0} {1}\r\n" +
                "Content-Type: {2}\r\n" +
                "Content-Length: {3}\r\n" +
                "Cache-Control: no-store, no-cache, must-revalidate\r\n" +
                "Access-Control-Allow-Origin: *\r\n" +
                "Connection: close\r\n\r\n",
                statusCode, statusText, contentType, body.Length);
            byte[] headerBytes = Encoding.ASCII.GetBytes(header);
            stream.Write(headerBytes, 0, headerBytes.Length);
            stream.Write(body, 0, body.Length);
        }
    }

    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            int port = 8765;
            if (args.Length > 0)
            {
                int parsed;
                if (int.TryParse(args[0], out parsed) && parsed > 0 && parsed < 65536)
                {
                    port = parsed;
                }
            }

            try
            {
                ServerApp app = new ServerApp(baseDir, port);
                app.Run();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[ERRO] " + ex.Message);
                Environment.Exit(1);
            }
        }
    }
}
