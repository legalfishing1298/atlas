using Foundation;
using WebKit;

namespace Atlas.iOS;

/// <summary>Serves the bundled interface at atlas://app/… from the app bundle's web/ folder, and nothing outside it.</summary>
public sealed class BundleSchemeHandler(string webRoot) : NSObject, IWKUrlSchemeHandler
{
    public const string Scheme = "atlas";
    private readonly string root = Path.GetFullPath(webRoot) + Path.DirectorySeparatorChar;

    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html", [".js"] = "text/javascript", [".mjs"] = "text/javascript", [".css"] = "text/css",
        [".json"] = "application/json", [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg",
        [".svg"] = "image/svg+xml", [".webp"] = "image/webp", [".woff2"] = "font/woff2", [".woff"] = "font/woff", [".ico"] = "image/x-icon",
    };

    [Export("webView:startURLSchemeTask:")]
    public void StartUrlSchemeTask(WKWebView webView, IWKUrlSchemeTask urlSchemeTask)
    {
        var url = urlSchemeTask.Request.Url;
        var relative = Uri.UnescapeDataString(url.Path ?? "/").TrimStart('/');
        if (relative.Length == 0) relative = "index.html";
        var path = Path.GetFullPath(Path.Combine(root, relative));
        if (url.Host != "app" || !path.StartsWith(root, StringComparison.Ordinal) || !File.Exists(path))
        {
            urlSchemeTask.DidFailWithError(new NSError(NSError.NSUrlErrorDomain, (int)NSUrlError.FileDoesNotExist));
            return;
        }
        var headers = new NSMutableDictionary
        {
            ["Content-Type"] = new NSString(Types.GetValueOrDefault(Path.GetExtension(path), "application/octet-stream")),
            ["Cache-Control"] = new NSString("no-cache"),
        };
        using var response = new NSHttpUrlResponse(url, 200, "HTTP/1.1", NSDictionary<NSString, NSString>.FromObjectsAndKeys(
            headers.Values.ToArray(), headers.Keys.ToArray(), (nint)headers.Count));
        urlSchemeTask.DidReceiveResponse(response);
        urlSchemeTask.DidReceiveData(NSData.FromFile(path));
        urlSchemeTask.DidFinish();
    }

    [Export("webView:stopURLSchemeTask:")]
    public void StopUrlSchemeTask(WKWebView webView, IWKUrlSchemeTask urlSchemeTask) { }
}
