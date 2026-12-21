using Android.App;
using Android.Views;
using Android.Webkit;
using Java.Interop;
using SkiaSharp;
using System.Text.Json;

namespace EraFlow;

public sealed class JsBridge(Action<string> callback) : Java.Lang.Object
{
    [JavascriptInterface, Export("call")] public void Call(string json) => callback(json);
}

public sealed class LocalClient(Action loaded, Func<string, bool> allowed) : WebViewClient
{
    public override void OnPageFinished(WebView? view, string? url) { base.OnPageFinished(view, url); loaded(); }
    public override bool ShouldOverrideUrlLoading(WebView? view, IWebResourceRequest? request) => !allowed(request?.Url?.ToString() ?? "");
    public override bool ShouldOverrideUrlLoading(WebView? view, string? url) => !allowed(url ?? "");
}

public static class Platform
{
    public static void Configure(Activity activity, WebView view, bool play)
    {
#if ERAFLOW_TEST
        WebView.SetWebContentsDebuggingEnabled(true);
#endif
        view.Settings.JavaScriptEnabled = true;
        view.Settings.DomStorageEnabled = true;
        view.Settings.AllowFileAccess = false;
        view.Settings.AllowContentAccess = false;
        view.Settings.SetSupportZoom(false);
        view.Settings.MediaPlaybackRequiresUserGesture = true;
        view.SetBackgroundColor(Android.Graphics.Color.ParseColor(play ? "#11150f" : "#f5f7f0"));
    }

    public static void EnableImmersive(Activity activity)
    {
        var window = activity.Window;
        if (window == null) return;
        if (OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            var attrs = window.Attributes;
            if (attrs != null)
            {
                attrs.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
                window.Attributes = attrs;
            }
        }
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            window.SetDecorFitsSystemWindows(false);
            var controller = window.InsetsController;
            if (controller != null)
            {
                controller.Hide(WindowInsets.Type.StatusBars() | WindowInsets.Type.NavigationBars());
                controller.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
            }
        }
        else
        {
#pragma warning disable CA1422
            window.DecorView.SystemUiVisibility = (StatusBarVisibility)(
                SystemUiFlags.ImmersiveSticky
                | SystemUiFlags.Fullscreen
                | SystemUiFlags.HideNavigation
                | SystemUiFlags.LayoutFullscreen
                | SystemUiFlags.LayoutHideNavigation
                | SystemUiFlags.LayoutStable);
#pragma warning restore CA1422
        }
    }

    public static void SetContent(Activity activity, WebView view, bool immersive = false)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(28) && activity.Window != null)
        {
            var attrs = activity.Window.Attributes;
            if (attrs != null)
            {
                attrs.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
                activity.Window.Attributes = attrs;
            }
        }
        var root = new Android.Widget.FrameLayout(activity);
        root.AddView(view, new Android.Widget.FrameLayout.LayoutParams(-1, -1));
        activity.SetContentView(root);
        if (immersive)
        {
            EnableImmersive(activity);
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                root.SetOnApplyWindowInsetsListener(new ImmersiveInsets());
                root.RequestApplyInsets();
            }
        }
        else if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            root.SetOnApplyWindowInsetsListener(new Insets());
            root.RequestApplyInsets();
        }
    }

    sealed class ImmersiveInsets : Java.Lang.Object, Android.Views.View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(Android.Views.View? view, WindowInsets? insets)
        {
            // Full edge-to-edge when playing; only pad for soft keyboard (IME) if visible.
            if (insets != null && OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var ime = insets.GetInsets(WindowInsets.Type.Ime());
                view?.SetPadding(ime.Left, 0, ime.Right, ime.Bottom);
            }
            return insets!;
        }
    }

    sealed class Insets : Java.Lang.Object, Android.Views.View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(Android.Views.View? view, WindowInsets? insets)
        {
            if (insets != null && OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var b = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.Ime());
                view?.SetPadding(b.Left, b.Top, b.Right, b.Bottom);
            }
            return insets!;
        }
    }

    public static void Send(Activity a, WebView web, string method, object data)
        => a.RunOnUiThread(() => web.EvaluateJavascript($"window.Era?.{method}({JsonSerializer.Serialize(data)})", null));

    public static void Fonts(Activity activity)
    {
        using var input = activity.Assets!.Open("fonts/BIZUDGothic-Regular.ttf");
        using var memory = new MemoryStream();
        input.CopyTo(memory);
        using var data = SKData.CreateCopy(memory.ToArray());
        var face = SKTypeface.FromData(data);
        System.Drawing.FontResolver.Register(face.FamilyName, face);
        System.Drawing.FontResolver.Fallback = face;
    }
}