using Key84.Native;

namespace Key84.Services;

/// <summary>
/// The VI/EN hotkey as the engine stores it (vSwitchKeyStatus): low byte is a
/// virtual-key code, or 0xFF for a modifier-only combination; bit 8 Ctrl,
/// bit 9 Alt, bit 10 Win, bit 11 Shift. 0 means no hotkey.
/// </summary>
public static class SwitchKey
{
    public const int Ctrl = 0x100, Alt = 0x200, Win = 0x400, Shift = 0x800;
    public const int ModifierMask = 0xF00;
    public const int ModifierOnlyKey = 0xFF;

    /// <summary>Ctrl+Shift: what Vietnamese Windows users already expect.</summary>
    public const int Default = Ctrl | Shift | ModifierOnlyKey;

    public static int KeyOf(int value) => value & 0xFF;
    public static bool IsModifierOnly(int value) => value != 0 && KeyOf(value) == ModifierOnlyKey;

    public static int ModifierCount(int value)
    {
        int count = 0;
        foreach (int bit in new[] { Ctrl, Alt, Win, Shift })
            if ((value & bit) != 0) count++;
        return count;
    }

    /// <summary>
    /// A combination is usable when it cannot be produced by ordinary typing:
    /// a key with at least one modifier, or two or more modifiers alone.
    /// Shift+letter is typing, so Shift does not count on its own with a key.
    /// </summary>
    public static bool IsValid(int value)
    {
        if (value == 0) return true;
        int mods = value & ModifierMask;
        if (IsModifierOnly(value)) return ModifierCount(value) >= 2;
        return (mods & ~Shift) != 0;
    }

    public static string ModifiersText(int value)
    {
        var parts = new List<string>();
        if ((value & Ctrl) != 0) parts.Add("Ctrl");
        if ((value & Alt) != 0) parts.Add("Alt");
        if ((value & Shift) != 0) parts.Add("Shift");
        if ((value & Win) != 0) parts.Add("Win");
        return string.Join(" + ", parts);
    }

    public static string DisplayString(int value)
    {
        if (value == 0) return "Chưa đặt";
        string mods = ModifiersText(value);
        if (IsModifierOnly(value)) return mods;
        string key = KeyName(KeyOf(value));
        return mods.Length == 0 ? key : mods + " + " + key;
    }

    public static string KeyName(int vk)
    {
        if (vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A) return ((char)vk).ToString();
        if (vk is >= 0x70 and <= 0x87) return "F" + (vk - 0x6F);
        switch (vk)
        {
            case 0x20: return "Space";
            case 0x0D: return "Enter";
            case 0x09: return "Tab";
            case 0x08: return "Backspace";
            case 0x1B: return "Esc";
            case 0xC0: return "`";
            case 0xBD: return "-";
            case 0xBB: return "=";
            case 0xDB: return "[";
            case 0xDD: return "]";
            case 0xDC: return "\\";
            case 0xBA: return ";";
            case 0xDE: return "'";
            case 0xBC: return ",";
            case 0xBE: return ".";
            case 0xBF: return "/";
        }
        // Anything else: ask Windows what the key is called on this keyboard.
        try
        {
            uint scan = Win32.MapVirtualKey((uint)vk, 0);
            if (scan != 0)
            {
                var buffer = new char[64];
                int length = Win32.GetKeyNameText((int)(scan << 16), buffer, buffer.Length);
                if (length > 0) return new string(buffer, 0, length);
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            // Not on Windows (unit tests of the pure parts): fall through.
        }
        return "Phím " + vk;
    }
}
