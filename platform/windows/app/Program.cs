using Key84.Services;
using Velopack;

namespace Key84;

/// <summary>
/// Entry point. Velopack has to see the process first: the installer and the
/// updater start Key84.exe with special arguments (after install, before
/// uninstall, after an update) and expect it to handle them and exit quickly,
/// before any window or keyboard hook exists.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build()
            // Uninstalling must not leave a sign-in entry pointing at a deleted file.
            .OnBeforeUninstallFastCallback(_ => StartupManager.Apply(false, string.Empty))
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
