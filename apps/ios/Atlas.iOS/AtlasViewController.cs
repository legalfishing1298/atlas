using System.Text.Json;
using Atlas.iOS.Emulation;
using Atlas.Mobile;
using Foundation;
using UIKit;
using UniformTypeIdentifiers;
using WebKit;

namespace Atlas.iOS;

/// <summary>
/// Shows Atlas's React interface (apps/desktop/dist, bundled as web/) and answers its commands in process. The page
/// reaches the host only through the "atlas" message handler; it has no network origin and no file access of its own.
/// </summary>
public sealed class AtlasViewController : UIViewController, IWKScriptMessageHandlerWithReply, IDevice
{
    private readonly MobileCommands commands;
    private WKWebView? web;

    public AtlasViewController()
    {
        var support = NSFileManager.DefaultManager.GetUrls(NSSearchPathDirectory.ApplicationSupportDirectory, NSSearchPathDomain.User)[0].Path!;
        var data = Path.Combine(support, "Atlas");
        Directory.CreateDirectory(data);
        var art = Path.Combine(NSBundle.MainBundle.BundlePath, "art");
        commands = new MobileCommands(new HostGateway(data), new ArtStore(art), new GameLibrary(data), this);
    }

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        var configuration = new WKWebViewConfiguration();
        configuration.SetUrlSchemeHandler(new BundleSchemeHandler(Path.Combine(NSBundle.MainBundle.BundlePath, "web")), BundleSchemeHandler.Scheme);
        configuration.UserContentController.AddScriptMessageHandler(this, WKContentWorld.Page, "atlas");
        configuration.UserContentController.AddUserScript(new WKUserScript(
            new NSString("document.documentElement.dataset.platform = 'ios';"), WKUserScriptInjectionTime.AtDocumentStart, true));
        // Edge to edge: the page draws under the status bar, notch and home bar and pads itself with the CSS safe-area
        // insets (styles.css, iPhone rules). Done here so the shared index.html stays as desktop has it.
        configuration.UserContentController.AddUserScript(new WKUserScript(new NSString(
            "document.querySelector('meta[name=viewport]')?.setAttribute('content', 'width=device-width, initial-scale=1.0, viewport-fit=cover');"),
            WKUserScriptInjectionTime.AtDocumentEnd, true));
        web = new WKWebView(View!.Bounds, configuration)
        {
            AutoresizingMask = UIViewAutoresizing.FlexibleDimensions,
            Opaque = false,
            BackgroundColor = UIColor.SystemBackground,
        };
#if DEBUG
        // Development only: Safari's Web Inspector can attach, and page errors and failed loads reach the device log.
        if (OperatingSystem.IsIOSVersionAtLeast(16, 4)) web.Inspectable = true;
        configuration.UserContentController.AddScriptMessageHandler(new DebugLog(), "atlasLog");
        configuration.UserContentController.AddUserScript(new WKUserScript(new NSString(
            "addEventListener('error', e => webkit.messageHandlers.atlasLog.postMessage('error: ' + e.message + ' ' + (e.filename || (e.target && (e.target.src || e.target.href)) || '')), true);" +
            "addEventListener('unhandledrejection', e => webkit.messageHandlers.atlasLog.postMessage('rejection: ' + String(e.reason)));"),
            WKUserScriptInjectionTime.AtDocumentStart, true));
        web.NavigationDelegate = new DebugNavigation();
#endif
        web.ScrollView.ContentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentBehavior.Never;
        View.AddSubview(web);
        web.LoadRequest(new NSUrlRequest(new NSUrl($"{BundleSchemeHandler.Scheme}://app/index.html")));
    }

    /// <summary>One command from the page; the reply is always {ok, result | error} JSON, sent on the main thread.</summary>
    public void DidReceiveScriptMessage(WKUserContentController userContentController, WKScriptMessage message, Action<NSObject, NSString> replyHandler)
    {
        _ = Answer(message.Body?.ToString() ?? "", reply => InvokeOnMainThread(() => replyHandler(new NSString(reply), null!)));
    }

    private async Task Answer(string body, Action<string> reply)
    {
        string text;
        try
        {
            using var request = JsonDocument.Parse(body);
            var command = request.RootElement.GetProperty("command").GetString() ?? "";
            var args = request.RootElement.TryGetProperty("args", out var a) ? a.Clone() : default;
            var result = await commands.DispatchAsync(command, args);
            text = JsonSerializer.Serialize(new { ok = true, result }, HostGateway.Json);
        }
        catch (Exception error)
        {
            text = JsonSerializer.Serialize(new { ok = false, error = error.Message }, HostGateway.Json);
        }
        reply(text);
    }

    // ---------- IDevice: the system document picker and export sheet ----------

    public Task<PickedFile?> PickFileAsync(string purpose)
    {
        var done = new TaskCompletionSource<PickedFile?>(TaskCreationOptions.RunContinuationsAsynchronously);
        InvokeOnMainThread(() =>
        {
            if (purpose == "Switch firmware")
            {
                // Firmware is usually a folder of .nca files. iOS cannot hand over a copy of a folder, so Atlas reads the
                // chosen one in place, only while installing, and never changes it.
                var folderPicker = new UIDocumentPickerViewController([UTTypes.Folder, UTTypes.Zip], false) { AllowsMultipleSelection = false };
                folderPicker.Delegate = new PickerDelegate(urls =>
                {
                    if (urls is not [{ Path: { } path } url, ..] || !url.StartAccessingSecurityScopedResource()) { done.TrySetResult(null); return; }
                    scoped = url;
                    done.TrySetResult(new PickedFile(path, url.LastPathComponent ?? Path.GetFileName(path), true));
                });
                PresentViewController(folderPicker, true, null);
                return;
            }
            // asCopy: iOS gives Atlas its own copy; the chosen original is never opened by Atlas.
            var picker = new UIDocumentPickerViewController([UTTypes.Data], true) { AllowsMultipleSelection = false };
            picker.Delegate = new PickerDelegate(urls =>
                done.TrySetResult(urls is [{ Path: { } path } url, ..] ? new PickedFile(path, url.LastPathComponent ?? Path.GetFileName(path)) : null));
            PresentViewController(picker, true, null);
        });
        return done.Task;
    }

    public Task<bool> ExportAsync(string file)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        InvokeOnMainThread(() =>
        {
            var exporter = new UIDocumentPickerViewController([NSUrl.CreateFileUrl(file, false, null)], true);
            exporter.Delegate = new PickerDelegate(urls => done.TrySetResult(urls is { Length: > 0 }));
            PresentViewController(exporter, true, null);
        });
        return done.Task;
    }

#if DEBUG
    private sealed class DebugLog : NSObject, IWKScriptMessageHandler
    {
        public void DidReceiveScriptMessage(WKUserContentController controller, WKScriptMessage message) => Console.WriteLine($"[Atlas page] {message.Body}");
    }

    private sealed class DebugNavigation : WKNavigationDelegate
    {
        public override void DidFinishNavigation(WKWebView webView, WKNavigation navigation) => Console.WriteLine($"[Atlas page] loaded {webView.Url}");
        public override void DidFailProvisionalNavigation(WKWebView webView, WKNavigation navigation, NSError error) => Console.WriteLine($"[Atlas page] load failed: {error}");
        public override void DidFailNavigation(WKWebView webView, WKNavigation navigation, NSError error) => Console.WriteLine($"[Atlas page] failed: {error}");
    }
#endif

    // ---------- IDevice: the built-in emulator ----------

    /// <summary>mGBA is compiled in for Game Boy, Game Boy Color and Game Boy Advance; melonDS for Nintendo DS;
    /// Azahar's and Dolphin's libretro cores are bundled in device builds for 3DS and GameCube.</summary>
    public bool CanPlay(string format) => format is "gba" or "gb" or "gbc" or "nds" || (format == "3ds" && AzaharCore.Available)
        || (GameLibrary.DiscFormats.Contains(format) && DolphinCore.Available) || (format is "nsp" or "xci" && Ryujinx.Available);

    public (bool Keys, string Firmware) SwitchStatus() =>
        Ryujinx.Available ? (File.Exists(Path.Combine(Ryujinx.KeysFolder, "prod.keys")), Ryujinx.FirmwareVersion()) : (false, "");

    public void ImportSwitchKeys(string path)
    {
        Directory.CreateDirectory(Ryujinx.KeysFolder);
        var target = Path.Combine(Ryujinx.KeysFolder, "prod.keys");
        File.Copy(path, target + ".tmp", true);
        File.Move(target + ".tmp", target, true);
        Ryujinx.LoadKeys();
    }

    /// <summary>The folder the player chose, readable until the install finishes.</summary>
    private NSUrl? scoped;

    public string? InstallSwitchFirmware(string path)
    {
        try { return Ryujinx.InstallFirmware(path); }
        finally { scoped?.StopAccessingSecurityScopedResource(); scoped = null; }
    }

    public async Task<byte[]?> PlayAsync(string gamePath, string title, string checkpoint, byte[]? save = null)
    {
        if (Path.GetExtension(gamePath).ToLowerInvariant() is ".nsp" or ".xci")
        {
            var saveFile = GameLibrary.SwitchSaveFile(title) ?? throw new InvalidOperationException("Atlas doesn’t know where this Switch game saves.");
            var started = new TaskCompletionSource<SwitchPlayerViewController>(TaskCreationOptions.RunContinuationsAsynchronously);
            InvokeOnMainThread(() =>
            {
                var player = new SwitchPlayerViewController(gamePath, title, saveFile) { ModalPresentationStyle = UIModalPresentationStyle.FullScreen };
                PresentViewController(player, true, () => started.TrySetResult(player));
            });
            return await (await started.Task).Finished.Task;
        }
        var scratch = Path.Combine(Path.GetTempPath(), "mgba");
        var shown = new TaskCompletionSource<PlayerViewController>(TaskCreationOptions.RunContinuationsAsynchronously);
        InvokeOnMainThread(() =>
        {
            IGameCore core = Path.GetExtension(gamePath).ToLowerInvariant() switch { ".nds" => new MelonCore(), ".3ds" => new AzaharCore(), var e when GameLibrary.DiscFormats.Contains(e.TrimStart('.')) => new DolphinCore(), _ => new MgbaCore() };
            var player = new PlayerViewController(core, gamePath, save, title, scratch, checkpoint) { ModalPresentationStyle = UIModalPresentationStyle.FullScreen };
            PresentViewController(player, true, () => shown.TrySetResult(player));
        });
        return await (await shown.Task).Finished.Task;
    }

    private sealed class PickerDelegate(Action<NSUrl[]?> finished) : UIDocumentPickerDelegate
    {
        public override void DidPickDocument(UIDocumentPickerViewController controller, NSUrl[] urls) => finished(urls);
        public override void WasCancelled(UIDocumentPickerViewController controller) => finished(null);
    }
}
