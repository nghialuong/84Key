using System.Diagnostics;
using Key84.Native;

namespace Key84.Services;

/// <summary>
/// Looks for the two things that make any Vietnamese input method misbehave:
/// another one running at the same time, and the Windows keyboard itself being
/// set to Vietnamese. 84Key does not try to cooperate with either; it tells the
/// user, who is the only one able to fix it.
/// </summary>
public static class ConflictDetector
{
    /// <summary>Process name (no extension, lower case) -> name shown to the user.</summary>
    private static readonly Dictionary<string, string> KnownInputMethods = new()
    {
        ["unikeynt"] = "UniKey",
        ["unikey"] = "UniKey",
        ["evkey64"] = "EVKey",
        ["evkey32"] = "EVKey",
        ["evkey"] = "EVKey",
        ["openkey64"] = "OpenKey",
        ["openkey32"] = "OpenKey",
        ["openkey"] = "OpenKey",
        ["gotiengviet"] = "GõTiếngViệt",
        ["vietkey"] = "Vietkey",
    };

    private const int VietnameseLanguageId = 0x042A;

    /// <summary>Names of other Vietnamese input methods running right now.</summary>
    public static IReadOnlyList<string> RunningInputMethods()
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (Process process in Process.GetProcesses())
        {
            try
            {
                if (KnownInputMethods.TryGetValue(process.ProcessName.ToLowerInvariant(), out string? name))
                    found.Add(name);
            }
            catch (InvalidOperationException)
            {
                // The process exited while we were looking at it.
            }
            finally
            {
                process.Dispose();
            }
        }
        return found.ToList();
    }

    /// <summary>
    /// True when the window being typed into uses a Vietnamese Windows keyboard
    /// (the built-in Telex/VNI keyboards), which would add its own diacritics on
    /// top of 84Key's.
    /// </summary>
    public static bool IsWindowsKeyboardVietnamese()
    {
        IntPtr window = Win32.GetForegroundWindow();
        uint thread = window == IntPtr.Zero ? 0 : Win32.GetWindowThreadProcessId(window, IntPtr.Zero);
        long layout = Win32.GetKeyboardLayout(thread).ToInt64();
        return (layout & 0xFFFF) == VietnameseLanguageId;
    }

    public static string? Describe(IReadOnlyList<string> inputMethods, bool windowsKeyboardVietnamese)
    {
        var parts = new List<string>();
        if (inputMethods.Count > 0)
            parts.Add($"• {string.Join(", ", inputMethods)} đang chạy cùng lúc. Hãy thoát bộ gõ đó để tránh lặp ký tự hoặc sai dấu.");
        if (windowsKeyboardVietnamese)
            parts.Add("• Bàn phím Windows đang đặt là Tiếng Việt. Hãy chuyển sang bàn phím tiếng Anh (English) bằng Win + Space.");
        // One problem per line: each has its own fix.
        return parts.Count == 0 ? null : string.Join("\n", parts);
    }
}
