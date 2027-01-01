using System.IO;
using Microsoft.Web.WebView2.Core;

namespace QikVu.App.Services;

internal static class WebViewEnvironmentHelper
{
    private static readonly object SyncLock = new();
    private static Task<CoreWebView2Environment>? _sharedEnvironmentTask;

    public static Task<CoreWebView2Environment> GetSharedEnvironmentAsync()
    {
        lock (SyncLock)
        {
            if (_sharedEnvironmentTask is not null &&
                !_sharedEnvironmentTask.IsFaulted &&
                !_sharedEnvironmentTask.IsCanceled)
            {
                return _sharedEnvironmentTask;
            }

            _sharedEnvironmentTask = CreateEnvironmentAsync();
            return _sharedEnvironmentTask;
        }
    }

    private static async Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        string userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QikVu", "WebView2Cache");
        Directory.CreateDirectory(userData);

        var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
        return await CoreWebView2Environment.CreateAsync(null, userData, options);
    }
}
