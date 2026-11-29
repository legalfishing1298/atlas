using System.Runtime.InteropServices;
using Foundation;
using UIKit;

namespace Atlas.iOS;

[Register("AppDelegate")]
public sealed class AppDelegate : UIApplicationDelegate
{
    [DllImport("libc")] private static extern int open(string path, int flags, int mode);
    [DllImport("libc")] private static extern int dup2(int from, int to);

    /// <summary>
    /// Console output (Atlas's and the emulators', including the Switch engine's) also goes to Library/Caches/console.log,
    /// replaced at each launch, so it can be read over the cable when StikDebug launched Atlas and no console is attached.
    /// It holds only what the app prints: no saves, keys or game data.
    /// </summary>
    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        if (!System.Diagnostics.Debugger.IsAttached)
        {
            var caches = NSSearchPath.GetDirectories(NSSearchPathDirectory.CachesDirectory, NSSearchPathDomain.User)[0];
            var fd = open(Path.Combine(caches, "console.log"), 0x0001 | 0x0200 | 0x0400, 0x1A4); // write, create, truncate; 0644
            if (fd >= 0) { dup2(fd, 1); dup2(fd, 2); }
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
        }
        return true;
    }
}

[Register("SceneDelegate")]
public sealed class SceneDelegate : UIResponder, IUIWindowSceneDelegate
{
    [Export("window")]
    public UIWindow? Window { get; set; }

    [Export("scene:willConnectToSession:options:")]
    public void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        if (scene is not UIWindowScene windowScene) return;
        Window = new UIWindow(windowScene) { RootViewController = new AtlasViewController() };
        Window.MakeKeyAndVisible();
    }
}
