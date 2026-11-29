using System.Runtime.InteropServices;
using System.Text;

namespace SessionPaws.App.Services;

public static class ClaudeDesktopPresenceDetector
{
    private static readonly string[] IgnoredTitles =
    [
        "SessionPaws",
        "SessionPaws 设置",
    ];

    public static bool IsWindowTitleMatch(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        var normalized = title.Trim();
        if (IgnoredTitles.Any(
                ignored => normalized.Equals(
                    ignored,
                    StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (normalized.StartsWith("Claude Code", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return normalized.Equals("Claude", StringComparison.OrdinalIgnoreCase) ||
               normalized.StartsWith("Claude ", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAnyClaudeWindowVisible()
    {
        try
        {
            var found = false;
            EnumWindows(
                (window, _) =>
                {
                    if (!IsWindowVisible(window))
                    {
                        return true;
                    }

                    var titleLength = GetWindowTextLength(window);
                    if (titleLength <= 0)
                    {
                        return true;
                    }

                    var title = new StringBuilder(titleLength + 1);
                    _ = GetWindowText(window, title, title.Capacity);
                    if (!IsWindowTitleMatch(title.ToString()))
                    {
                        return true;
                    }

                    found = true;
                    return false;
                },
                IntPtr.Zero);
            return found;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return false;
        }
    }

    private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(
        EnumWindowsProc callback,
        IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(
        IntPtr window,
        StringBuilder text,
        int maxCount);
}
