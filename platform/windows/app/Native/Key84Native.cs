using System.Runtime.InteropServices;

namespace Key84.Native;

/// <summary>
/// P/Invoke surface of Key84Native.dll (see native/include/Key84Native.h).
/// The DLL owns the typing engine, the keyboard hook and SendInput; nothing
/// typed ever crosses this boundary.
/// </summary>
internal static partial class Key84Native
{
    private const string Dll = "Key84Native";

    public const int StateRunning = 0x01;
    public const int StatePausedElevated = 0x02;
    public const int StatePausedExcluded = 0x04;
    public const int StatePausedPassword = 0x08;

    public const int NotifyLanguage = 1;
    public const int NotifyState = 2;

    [LibraryImport(Dll, EntryPoint = "key84_load_dictionaries", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int LoadDictionaries(string englishWordsPath, string vietTelexPath);

    [LibraryImport(Dll, EntryPoint = "key84_start")]
    public static partial int Start();

    [LibraryImport(Dll, EntryPoint = "key84_stop")]
    public static partial void Stop();

    [LibraryImport(Dll, EntryPoint = "key84_is_running")]
    public static partial int IsRunning();

    [LibraryImport(Dll, EntryPoint = "key84_set_option", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int SetOption(string name, int value);

    [LibraryImport(Dll, EntryPoint = "key84_get_option", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int GetOption(string name);

    [LibraryImport(Dll, EntryPoint = "key84_set_switch_key_capture")]
    public static partial void SetSwitchKeyCapture(int active);

    [LibraryImport(Dll, EntryPoint = "key84_set_excluded_apps", StringMarshalling = StringMarshalling.Utf16)]
    public static partial void SetExcludedApps(string exeNames);

    [LibraryImport(Dll, EntryPoint = "key84_get_state")]
    public static partial int GetState();

    [LibraryImport(Dll, EntryPoint = "key84_set_notify_window")]
    public static partial void SetNotifyWindow(IntPtr hwnd, uint message);

    [LibraryImport(Dll, EntryPoint = "key84_get_foreground_app")]
    public static unsafe partial int GetForegroundApp(char* buffer, int capacity);

    [LibraryImport(Dll, EntryPoint = "key84_smart_switch_load")]
    public static unsafe partial void SmartSwitchLoad(byte* data, int size);

    [LibraryImport(Dll, EntryPoint = "key84_smart_switch_save")]
    public static unsafe partial int SmartSwitchSave(byte* buffer, int capacity);

    [StructLayout(LayoutKind.Sequential)]
    public struct Stats
    {
        public uint StructSize;
        public uint HookReinstalls;
        public ulong KeysSeen;
        public ulong KeysTransformed;
        public uint SlowestCallbackUs;
        public uint KeysRaced;
    }

    [LibraryImport(Dll, EntryPoint = "key84_get_stats")]
    public static partial void GetStats(ref Stats stats);
}
