using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AppDock
{
    /// <summary>An extension added to AppDock. It is copied into AppDock's own folder and runs in every app.</summary>
    public class ExtensionConfig
    {
        public string Id { get; set; } = "";          // Chrome Web Store id, or a generated one
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Source { get; set; } = "";      // e.g. "Chrome · Default"
        public bool Enabled { get; set; } = true;
        public string RuntimeId { get; set; } = "";   // id the browser engine gives it (same in every app)
        public string RuntimeName { get; set; } = "";
    }

    /// <summary>An extension found in Chrome or Edge on this PC.</summary>
    class FoundExtension
    {
        public string Id, Name, Version, Path, Source, IconPath;
    }

    /// <summary>Reads extension folders and copies them into AppDock.</summary>
    static class ExtensionStore
    {
        public static string Folder => System.IO.Path.Combine(AppSettings.Folder, "extensions");

        public static string PathOf(ExtensionConfig e) => System.IO.Path.Combine(Folder, e.Id);

        /// <summary>Extensions installed in Chrome and Edge (all profiles), newest version of each, no duplicates.</summary>
        public static List<FoundExtension> ScanBrowsers()
        {
            var found = new Dictionary<string, FoundExtension>();
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (var (browser, root) in new[]
            {
                ("Chrome", System.IO.Path.Combine(local, @"Google\Chrome\User Data")),
                ("Edge", System.IO.Path.Combine(local, @"Microsoft\Edge\User Data")),
                ("Brave", System.IO.Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data")),
            })
            {
                if (!Directory.Exists(root)) continue;
                foreach (var profile in SafeDirs(root))
                {
                    var extRoot = System.IO.Path.Combine(profile, "Extensions");
                    if (!Directory.Exists(extRoot)) continue;
                    foreach (var extDir in SafeDirs(extRoot))
                    {
                        var id = System.IO.Path.GetFileName(extDir);
                        if (found.ContainsKey(id)) continue;
                        var verDir = SafeDirs(extDir).OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                        if (verDir == null) continue;
                        var m = ReadManifest(verDir);
                        if (m == null || IsBuiltIn(m.Value)) continue;
                        found[id] = new FoundExtension
                        {
                            Id = id, Name = m.Value.Name, Version = m.Value.Version, Path = verDir,
                            Source = $"{browser} · {System.IO.Path.GetFileName(profile)}", IconPath = m.Value.Icon
                        };
                    }
                }
            }
            return found.Values.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static bool IsBuiltIn(Manifest m) =>
            m.Name.StartsWith("Microsoft Edge ", StringComparison.OrdinalIgnoreCase) || m.Name == "Edge relevant text changes" ||
            m.Name == "Chrome Web Store Payments" || m.Name == "Google Docs Offline";

        static IEnumerable<string> SafeDirs(string path)
        {
            try { return Directory.GetDirectories(path); } catch { return Array.Empty<string>(); }
        }

        public struct Manifest
        {
            public string Name, Version, Popup, Options, Icon;
            /// <summary>The extension's own websites: its homepage and the sites allowed to talk to it.</summary>
            public List<string> Sites;
            public int ManifestVersion;
        }

        /// <summary>Reads manifest.json, resolving translated names like __MSG_appName__.</summary>
        public static Manifest? ReadManifest(string dir)
        {
            try
            {
                var file = System.IO.Path.Combine(dir, "manifest.json");
                if (!File.Exists(file)) return null;
                using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                var r = doc.RootElement;
                string Str(JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                JsonElement Obj(string key) => r.TryGetProperty(key, out var v) ? v : default;

                var locale = Str(r, "default_locale");
                var m = new Manifest
                {
                    Name = Localize(dir, locale, Str(r, "name") ?? System.IO.Path.GetFileName(dir)),
                    Version = Str(r, "version") ?? "",
                    ManifestVersion = r.TryGetProperty("manifest_version", out var mv) && mv.TryGetInt32(out var n) ? n : 0,
                    Popup = Str(Obj("action"), "default_popup") ?? Str(Obj("browser_action"), "default_popup"),
                    Options = Str(Obj("options_ui"), "page") ?? Str(r, "options_page"),
                    Sites = new List<string>(),
                };
                var patterns = new List<string>();
                if (Str(r, "homepage_url") is string home) patterns.Add(home);
                if (r.TryGetProperty("externally_connectable", out var ec) && ec.TryGetProperty("matches", out var ms) && ms.ValueKind == JsonValueKind.Array)
                    patterns.AddRange(ms.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()));
                foreach (var pat in patterns)
                {
                    // "https://*.grammarly.com/*" -> "grammarly.com"
                    var h = pat.Contains("://") ? pat.Substring(pat.IndexOf("://") + 3) : pat;
                    h = h.Split('/')[0].Split(':')[0].TrimStart('*', '.').ToLowerInvariant();
                    if (h.StartsWith("www.")) h = h.Substring(4);
                    if (h.Contains('.') && !h.Contains('*') && h != "localhost" && !m.Sites.Contains(h)) m.Sites.Add(h);
                }
                if (r.TryGetProperty("icons", out var icons) && icons.ValueKind == JsonValueKind.Object)
                {
                    var best = icons.EnumerateObject()
                        .Select(p => (size: int.TryParse(p.Name, out var s) ? s : 0, path: p.Value.GetString()))
                        .Where(p => p.path != null)
                        .OrderBy(p => Math.Abs(p.size - 48)).FirstOrDefault();
                    if (best.path != null) m.Icon = System.IO.Path.Combine(dir, best.path.TrimStart('/').Replace('/', '\\'));
                }
                return m;
            }
            catch { return null; }
        }

        static string Localize(string dir, string locale, string text)
        {
            if (text == null || !text.StartsWith("__MSG_") || !text.EndsWith("__")) return text;
            var key = text.Substring(6, text.Length - 8);
            foreach (var loc in new[] { locale, "en", "en_US", "en_GB" }.Where(x => !string.IsNullOrEmpty(x)).Distinct())
            {
                try
                {
                    var file = System.IO.Path.Combine(dir, "_locales", loc, "messages.json");
                    if (!File.Exists(file)) continue;
                    using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                    foreach (var p in doc.RootElement.EnumerateObject())
                        if (string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase) && p.Value.TryGetProperty("message", out var msg))
                            return msg.GetString();
                }
                catch { }
            }
            return key;
        }

        /// <summary>Copies an extension folder into AppDock. Chrome's own "_metadata" folder is left out (unpacked extensions can't contain it).</summary>
        public static ExtensionConfig Install(string sourceDir, string id, string source)
        {
            var m = ReadManifest(sourceDir) ?? throw new InvalidOperationException("This folder has no manifest.json, so it isn't an extension.");
            if (string.IsNullOrEmpty(id)) id = "local_" + Guid.NewGuid().ToString("N").Substring(0, 12);
            var dest = System.IO.Path.Combine(Folder, id);
            if (Directory.Exists(dest)) Directory.Delete(dest, true);
            CopyDir(sourceDir, dest, top: true);
            ApplyCompat(dest);
            return new ExtensionConfig { Id = id, Name = m.Name, Version = m.Version, Source = source };
        }

        const string CompatFile = "appdock-compat.js", CompatWorker = "appdock-sw.js";

        /// <summary>
        /// The engine (WebView2) creates tabs for extensions but hands back no tab from chrome.tabs.create,
        /// which breaks sign-in flows like Grammarly's. AppDock adds a tiny script to its own copy of the extension
        /// that waits for the new tab and returns it. Returns true if the copy was changed.
        /// </summary>
        public static bool ApplyCompat(string dir)
        {
            try
            {
                var path = System.IO.Path.Combine(dir, "manifest.json");
                var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path)) as System.Text.Json.Nodes.JsonObject;
                var bg = root?["background"] as System.Text.Json.Nodes.JsonObject;
                var worker = bg?["service_worker"]?.GetValue<string>();
                if (worker == null) return false;
                File.WriteAllText(System.IO.Path.Combine(dir, CompatFile), CompatScript);
                if (worker == CompatWorker) return false;
                bool module = bg["type"]?.GetValue<string>() == "module";
                var orig = worker.TrimStart('/');
                File.WriteAllText(System.IO.Path.Combine(dir, CompatWorker), module
                    ? $"// Added by AppDock: compatibility fixes, then the extension's own worker.\nimport './{CompatFile}';\nimport './{orig}';\n"
                    : $"// Added by AppDock: compatibility fixes, then the extension's own worker.\nimportScripts('{CompatFile}', '{orig}');\n");
                bg["service_worker"] = CompatWorker;
                File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                return true;
            }
            catch { return false; }
        }

        const string CompatScript = @"// Added by AppDock. chrome.tabs.create resolves without a tab in WebView2; wait for the tab it opened.
(() => {
  if (!self.chrome || !chrome.tabs || !chrome.tabs.create || chrome.tabs.create.__appdock) return;
  const original = chrome.tabs.create.bind(chrome.tabs);
  const create = function (props, callback) {
    const result = new Promise((resolve, reject) => {
      let settled = false;
      const finish = (fn, value) => { if (settled) return; settled = true; chrome.tabs.onCreated.removeListener(onCreated); clearTimeout(timer); fn(value); };
      const onCreated = tab => finish(resolve, tab);
      const timer = setTimeout(() => finish(resolve, undefined), 15000);
      chrome.tabs.onCreated.addListener(onCreated);
      try {
        Promise.resolve(original(props)).then(tab => { if (tab && tab.id != null) finish(resolve, tab); }, err => finish(reject, err));
      } catch (err) { finish(reject, err); }
    });
    if (typeof callback === 'function') { result.then(t => callback(t), () => callback(undefined)); return; }
    return result;
  };
  create.__appdock = true;
  chrome.tabs.create = create;
})();
";

        static void CopyDir(string src, string dst, bool top)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, System.IO.Path.Combine(dst, System.IO.Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(src))
            {
                var name = System.IO.Path.GetFileName(d);
                if (top && name.StartsWith("_") && !name.Equals("_locales", StringComparison.OrdinalIgnoreCase)) continue;
                CopyDir(d, System.IO.Path.Combine(dst, name), false);
            }
        }

        public static void Delete(ExtensionConfig e)
        {
            try { var d = PathOf(e); if (Directory.Exists(d)) Directory.Delete(d, true); } catch { }
        }

        public static ImageSource Icon(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(path);
                bi.DecodePixelWidth = 64;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        public static ImageSource Icon(ExtensionConfig e) => Icon(ReadManifest(PathOf(e))?.Icon);
    }

    /// <summary>A small window showing an extension's popup or options page, inside one app's profile.</summary>
    class ExtensionWindow : Window
    {
        static bool IsWebLink(string uri) =>
            uri != null && (uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        public ExtensionWindow(Window owner, CoreWebView2Environment env, string profileName, string url, string title, bool large)
        {
            Owner = owner;
            Title = title;
            Width = large ? 900 : 380;
            Height = large ? 700 : 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Icon = owner.Icon;
            SetResourceReference(BackgroundProperty, "Bg");
            var wv = new WebView2();
            Content = wv;
            Loaded += async (o, e) =>
            {
                try
                {
                    var opts = env.CreateCoreWebView2ControllerOptions();
                    opts.ProfileName = profileName;
                    await wv.EnsureCoreWebView2Async(env, opts);
                    wv.CoreWebView2.Settings.IsStatusBarEnabled = false;
                    // A popup that asks to close itself (window.close) closes this window.
                    wv.CoreWebView2.WindowCloseRequested += (s, a) => Close();
                    // Links from an extension (e.g. Grammarly's "Sign in") open in your default browser, not in AppDock.
                    wv.CoreWebView2.NewWindowRequested += (s, a) =>
                    {
                        if (MainWindow.IsExtensionSignIn(a.Uri)) { MainWindow.OpenSignInWindow(Owner, env, profileName, a); return; }
                        a.Handled = true;
                        if (IsWebLink(a.Uri)) Ui.OpenExternal(a.Uri);
                    };
                    wv.CoreWebView2.NavigationStarting += (s, a) =>
                    {
                        if (!IsWebLink(a.Uri) || MainWindow.IsExtensionSignIn(a.Uri)) return;
                        a.Cancel = true;
                        Ui.OpenExternal(a.Uri);
                    };
                    wv.CoreWebView2.Navigate(url);
                }
                catch (Exception ex) { Dialog.Info(this, "Couldn't open the extension", ex.Message); Close(); }
            };
        }
    }

    public partial class MainWindow
    {
        /// <summary>Makes an app's browser profile match the extension list: adds new ones, turns them on or off, removes old ones.</summary>
        static HashSet<string> compatChanged;               // extension ids whose copy was just updated
        static readonly HashSet<string> compatReloaded = new HashSet<string>();  // profile|id already reloaded

        async Task SyncExtensions(CoreWebView2 core)
        {
            try
            {
                if (compatChanged == null)
                {
                    compatChanged = new HashSet<string>();
                    foreach (var cfg in settings.Extensions)
                        if (Directory.Exists(ExtensionStore.PathOf(cfg)) && ExtensionStore.ApplyCompat(ExtensionStore.PathOf(cfg))) compatChanged.Add(cfg.Id);
                }
                var installed = (await core.Profile.GetBrowserExtensionsAsync()).ToList();
                bool changed = false;
                foreach (var cfg in settings.Extensions)
                {
                    var match = installed.FirstOrDefault(i => i.Id == cfg.RuntimeId) ?? installed.FirstOrDefault(i => i.Name == cfg.RuntimeName && cfg.RuntimeName != "");
                    if (match == null)
                    {
                        if (!cfg.Enabled || !Directory.Exists(ExtensionStore.PathOf(cfg))) continue;
                        var added = await core.Profile.AddBrowserExtensionAsync(ExtensionStore.PathOf(cfg));
                        if (cfg.RuntimeId != added.Id || cfg.RuntimeName != added.Name) { cfg.RuntimeId = added.Id; cfg.RuntimeName = added.Name; changed = true; }
                    }
                    else
                    {
                        installed.Remove(match);
                        if (compatChanged.Contains(cfg.Id) && compatReloaded.Add(core.Profile.ProfileName + "|" + cfg.Id))
                        {
                            // load the updated copy in this app
                            await match.RemoveAsync();
                            var re = await core.Profile.AddBrowserExtensionAsync(ExtensionStore.PathOf(cfg));
                            if (cfg.RuntimeId != re.Id) { cfg.RuntimeId = re.Id; cfg.RuntimeName = re.Name; changed = true; }
                            if (!cfg.Enabled) await re.EnableAsync(false);
                        }
                        else if (match.IsEnabled != cfg.Enabled) await match.EnableAsync(cfg.Enabled);
                    }
                }
                // anything left was removed from AppDock
                foreach (var stale in installed) { try { await stale.RemoveAsync(); } catch { } }
                if (changed) settings.Save();
            }
            catch { }
        }

        /// <summary>
        /// An extension's own sign-in (Chrome's identity flow): the page sends its result to
        /// https://&lt;extension-id&gt;.chromiumapp.org/, which only the browser running the extension can catch.
        /// These pages must open inside AppDock, or the extension never gets signed in.
        /// </summary>
        internal static bool IsExtensionSignIn(string uri)
        {
            if (string.IsNullOrEmpty(uri)) return false;
            if (Icons.Host(uri).EndsWith(".chromiumapp.org", StringComparison.OrdinalIgnoreCase)) return true;
            var q = Uri.UnescapeDataString(uri);
            return q.IndexOf("redirect_uri=https://", StringComparison.OrdinalIgnoreCase) >= 0 && q.IndexOf(".chromiumapp.org", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// An extension's sign-in (e.g. Grammarly) opens in an AppDock pop-up that is the extension's own tab:
        /// you log in there, the page returns to https://&lt;extension-id&gt;.chromiumapp.org/, the extension
        /// reads the result from its tab and closes it.
        /// </summary>
        internal static async void OpenSignInWindow(Window owner, CoreWebView2Environment env, string profileName, CoreWebView2NewWindowRequestedEventArgs e)
        {
            var deferral = e.GetDeferral();
            Window w = null;
            try
            {
                w = new Window
                {
                    Title = "Sign in", Width = 500, Height = 720, Owner = owner,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = owner?.Icon
                };
                w.SetResourceReference(Window.BackgroundProperty, "Bg");
                var wv = new WebView2();
                var finishing = new Border { Padding = new Thickness(28), Visibility = Visibility.Collapsed };
                finishing.SetResourceReference(Border.BackgroundProperty, "Bg");
                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(Ui.Text("Finishing sign-in…", 18, "Text", FontWeights.SemiBold, true));
                info.Children.Add(new Border { Height = 8 });
                var detail = Ui.Text("This window closes by itself in a moment.", 13, "Muted", wrap: true);
                info.Children.Add(detail);
                finishing.Child = info;
                var grid = new Grid();
                grid.Children.Add(wv);
                grid.Children.Add(finishing);
                w.Content = grid;
                w.Show();

                var opts = env.CreateCoreWebView2ControllerOptions();
                opts.ProfileName = profileName;
                await wv.EnsureCoreWebView2Async(env, opts);
                var core = wv.CoreWebView2;
                core.Settings.IsStatusBarEnabled = false;
                core.DocumentTitleChanged += (s, x) => w.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? "Sign in" : core.DocumentTitle;
                // the extension closes its tab once it has the result
                core.WindowCloseRequested += (s, x) => w.Close();
                core.NavigationStarting += (s, x) =>
                {
                    if (!Icons.Host(x.Uri).EndsWith(".chromiumapp.org", StringComparison.OrdinalIgnoreCase)) return;
                    // let it "load" (it can't) so the extension sees the address; just hide the error page
                    wv.Visibility = Visibility.Hidden;
                    finishing.Visibility = Visibility.Visible;
                    var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
                    t.Tick += (s2, x2) => { t.Stop(); detail.Text = "If the extension still says you're signed out, close this window and choose Sign in again."; };
                    t.Start();
                };
                e.NewWindow = core;
                e.Handled = true;
            }
            catch (Exception ex) { e.Handled = true; w?.Close(); Dialog.Info(owner, "Couldn't open the sign-in page", ex.Message); }
            finally { deferral.Complete(); }
        }

        /// <summary>True if the link goes to the website of an extension you added (e.g. grammarly.com).</summary>
        bool IsExtensionSite(string uri)
        {
            if (string.IsNullOrEmpty(uri) || !uri.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return false;
            var host = Icons.Host(uri);
            foreach (var e in settings.Extensions.Where(x => x.Enabled))
                foreach (var site in ExtensionStore.ReadManifest(ExtensionStore.PathOf(e))?.Sites ?? new List<string>())
                    if (host == site || host.EndsWith("." + site)) return true;
            return false;
        }

        /// <summary>Applies the extension list to every awake app; sleeping apps catch up when they wake.</summary>
        async Task SyncExtensionsEverywhere()
        {
            foreach (var v in views.ToList())
            {
                var core = v.Web?.CoreWebView2;
                if (core != null) await SyncExtensions(core);
            }
        }

        void OpenExtension(ExtensionConfig cfg, bool options)
        {
            var app = current ?? views.FirstOrDefault(x => x.Web?.CoreWebView2 != null);
            if (app == null || env == null) { Dialog.Info(this, "Open an app first", "Extensions open inside an app, because each app keeps its own sign-ins."); return; }
            if (string.IsNullOrEmpty(cfg.RuntimeId)) { Dialog.Info(this, "Still setting up", $"{cfg.Name} is being added to your apps. Try again in a moment."); return; }
            var m = ExtensionStore.ReadManifest(ExtensionStore.PathOf(cfg));
            var page = options ? m?.Options : (m?.Popup ?? m?.Options);
            if (string.IsNullOrEmpty(page))
            {
                Dialog.Info(this, cfg.Name, "This extension has no window of its own. It works directly inside your apps' pages.");
                return;
            }
            var url = $"chrome-extension://{cfg.RuntimeId}/{page.TrimStart('/')}";
            new ExtensionWindow(this, env, "app_" + app.Config.Id, url, $"{cfg.Name} – {app.Config.Name}", options || m?.Popup == null).Show();
        }

        /// <summary>
        /// Copies an extension's sign-in from the app you have open to every other app: the website login
        /// (cookies for the extension's own sites, e.g. grammarly.com) goes into each app's storage, then the
        /// extension is reloaded there so it signs itself in. Everything stays on this PC.
        /// </summary>
        async Task ShareExtensionSignIn(ExtensionConfig cfg)
        {
            var from = current?.Web?.CoreWebView2 != null ? current : null;
            if (from == null || env == null) { Dialog.Info(this, "Open an app first", $"Open the app where {cfg.Name} is signed in, then try again."); return; }
            var sites = ExtensionStore.ReadManifest(ExtensionStore.PathOf(cfg))?.Sites ?? new List<string>();
            if (sites.Count == 0) { Dialog.Info(this, cfg.Name, "This extension has no website sign-in to share."); return; }
            var others = settings.Services.Where(x => x.Id != from.Config.Id).ToList();
            if (others.Count == 0) return;
            if (!Dialog.Confirm(this, $"Use {cfg.Name}'s sign-in in all apps?",
                $"Copies the {cfg.Name} sign-in from {from.Config.Name} to your other {others.Count} app{(others.Count == 1 ? "" : "s")}, replacing any {cfg.Name} sign-in they have. It stays on this PC.", "Copy sign-in")) return;

            // collect the source cookies for the extension's sites
            var cookies = new Dictionary<string, CoreWebView2Cookie>();
            foreach (var site in sites)
                foreach (var url in new[] { $"https://{site}/", $"https://www.{site}/", $"https://auth.{site}/", $"https://app.{site}/" })
                    foreach (var c in await from.Web.CoreWebView2.CookieManager.GetCookiesAsync(url))
                        cookies[c.Domain + "|" + c.Path + "|" + c.Name] = c;
            if (cookies.Count == 0) { Dialog.Info(this, "Not signed in here", $"{from.Config.Name} has no {cfg.Name} sign-in to copy. Sign in to {cfg.Name} in this app first."); return; }

            int done = 0; var failed = new List<string>();
            foreach (var app in others)
            {
                Window host = null;
                try
                {
                    // use the app's own view if it's awake, otherwise a hidden one on its storage
                    var core = views.FirstOrDefault(v => v.Config.Id == app.Id)?.Web?.CoreWebView2;
                    if (core == null)
                    {
                        var wv = new WebView2();
                        host = new Window { Width = 1, Height = 1, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false, Content = wv };
                        host.Show();
                        var opts = env.CreateCoreWebView2ControllerOptions();
                        opts.ProfileName = "app_" + app.Id;
                        await wv.EnsureCoreWebView2Async(env, opts);
                        core = wv.CoreWebView2;
                    }
                    var cm = core.CookieManager;
                    foreach (var c in cookies.Values)
                    {
                        var n = cm.CreateCookie(c.Name, c.Value, c.Domain, c.Path);
                        n.IsHttpOnly = c.IsHttpOnly; n.IsSecure = c.IsSecure; n.SameSite = c.SameSite;
                        if (!c.IsSession) n.Expires = c.Expires;
                        cm.AddOrUpdateCookie(n);
                    }
                    // reload the extension in that app so it picks up the sign-in
                    var ext = (await core.Profile.GetBrowserExtensionsAsync()).FirstOrDefault(x => x.Id == cfg.RuntimeId);
                    if (ext != null) await ext.RemoveAsync();
                    if (cfg.Enabled && Directory.Exists(ExtensionStore.PathOf(cfg)))
                    {
                        var re = await core.Profile.AddBrowserExtensionAsync(ExtensionStore.PathOf(cfg));
                        if (cfg.RuntimeId != re.Id) { cfg.RuntimeId = re.Id; cfg.RuntimeName = re.Name; settings.Save(); }
                    }
                    if (host != null) await Task.Delay(8000);  // give the extension time to sign in before closing
                    done++;
                }
                catch { failed.Add(app.Name); }
                finally { host?.Close(); }
            }
            Dialog.Info(this, failed.Count == 0 ? "Sign-in copied" : "Sign-in partly copied",
                $"{cfg.Name} should be signed in in {done} more app{(done == 1 ? "" : "s")} within a few seconds." +
                (failed.Count > 0 ? $" Couldn't copy to: {string.Join(", ", failed)}." : "") +
                $" If an app still shows Sign in, open {cfg.Name} there and sign in once.");
        }

        /// <summary>The puzzle-piece menu in the header.</summary>
        void ShowExtensionsMenu(FrameworkElement anchor)
        {
            var m = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            var on = settings.Extensions.Where(x => x.Enabled).ToList();
            if (on.Count == 0)
            {
                var none = new MenuItem { Header = "No extensions yet", IsEnabled = false };
                m.Items.Add(none);
            }
            foreach (var e in on)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                var icon = ExtensionStore.Icon(e);
                sp.Children.Add(icon != null ? new Image { Source = icon, Width = 16, Height = 16, Margin = new Thickness(0, 0, 10, 0) }
                                             : (UIElement)new TextBlock { Text = "\uEA86", FontFamily = Ui.IconFont, Width = 16, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
                sp.Children.Add(new TextBlock { Text = e.Name, VerticalAlignment = VerticalAlignment.Center });
                var item = new MenuItem { Header = sp, ToolTip = current != null ? $"Open {e.Name} for {current.Config.Name}" : null };
                System.Windows.Automation.AutomationProperties.SetName(item, e.Name);
                var ext = e;
                item.Click += (o, a) => OpenExtension(ext, false);
                m.Items.Add(item);
            }
            m.Items.Add(new Separator { Style = Ui.St("Sep") });
            if (current != null && settings.Services.Count > 1)
                foreach (var e in on.Where(x => ExtensionStore.ReadManifest(ExtensionStore.PathOf(x))?.Sites?.Count > 0))
                {
                    var ext = e;
                    m.Items.Add(MakeMenuItem("\uE8EE", $"Use {e.Name} sign-in from {current.Config.Name} in all apps", () => _ = ShareExtensionSignIn(ext)));
                }
            m.Items.Add(MakeMenuItem("\uE713", "Manage extensions…", () => ShowSettings("Extensions")));
            m.IsOpen = true;
        }

        // ---------- Settings → Extensions ----------

        void ExtensionsSection(StackPanel p)
        {
            var c = Ui.Card(p, "Your extensions", "They run in every app. Each app keeps its own extension sign-ins, like its own logins.");
            if (settings.Extensions.Count == 0)
            {
                var t = Ui.Text("No extensions yet. Add one from Chrome or Edge below.", 13, "SubText");
                t.Margin = new Thickness(0, 8, 0, 8);
                c.Children.Add(t);
            }
            bool first = true;
            foreach (var e in settings.Extensions.ToList())
            {
                var row = new Grid { Margin = new Thickness(0, first ? 6 : 0, 0, 0) };
                if (!first)
                {
                    var sep = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top };
                    sep.SetResourceReference(Border.BackgroundProperty, "Line");
                    row.Children.Add(sep);
                }
                first = false;
                var g = new Grid { Margin = new Thickness(0, 10, 0, 10) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(ExtIcon(ExtensionStore.Icon(e)));
                var info = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(Ui.Text(e.Name, 13.5, "Text", FontWeights.SemiBold));
                info.Children.Add(Ui.Text($"Version {e.Version} · from {e.Source}", 11.5, "SubText"));
                Grid.SetColumn(info, 1);
                g.Children.Add(info);
                var ext = e;
                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var m = ExtensionStore.ReadManifest(ExtensionStore.PathOf(e));
                if (m?.Popup != null || m?.Options != null)
                    actions.Children.Add(Ui.IconBtn("\uE8A7", "Open (in the app you have open)", () => OpenExtension(ext, false), 13));
                if (m?.Options != null)
                    actions.Children.Add(Ui.IconBtn("\uE713", "Extension options", () => OpenExtension(ext, true), 13));
                if (m?.Sites?.Count > 0 && settings.Services.Count > 1)
                    actions.Children.Add(Ui.IconBtn("\uE8EE", "Use this sign-in in all apps", () => _ = ShareExtensionSignIn(ext), 13));
                var tg = Ui.Toggle(e.Enabled, async v => { ext.Enabled = v; settings.Save(); await SyncExtensionsEverywhere(); ShowReloadHint(); });
                tg.Margin = new Thickness(8, 0, 4, 0);
                actions.Children.Add(tg);
                actions.Children.Add(Ui.IconBtn("\uE74D", "Remove", async () =>
                {
                    if (!Dialog.Confirm(this, $"Remove {ext.Name}?", "It's removed from all your apps, along with anything it saved.", "Remove", true)) return;
                    settings.Extensions.Remove(ext);
                    settings.Save();
                    await SyncExtensionsEverywhere();
                    ExtensionStore.Delete(ext);
                    settingsScroll.Content = BuildSection("Extensions");
                }, 13));
                Grid.SetColumn(actions, 2);
                g.Children.Add(actions);
                row.Children.Add(g);
                c.Children.Add(row);
            }

            c = Ui.Card(p, "Add an extension");
            Ui.Row(c, "From Chrome or Edge", "Pick from the extensions already installed in your browsers, like Grammarly.",
                Ui.Btn("Choose…", () => ShowBrowserExtensionPicker(), "PrimaryBtn", "\uE710"));
            Ui.Row(c, "From a folder", "An unpacked extension: a folder that contains manifest.json.",
                Ui.Btn("Choose folder…", AddExtensionFromFolder, glyph: "\uE8B7"));
            Ui.Row(c, "Reload all apps", "New extensions start working in a page after it reloads.",
                Ui.Btn("Reload", ReloadAllApps, glyph: "\uE72C"));

            c = Ui.Card(p, "Good to know");
            var note = Ui.Text("Extensions that work inside web pages, like Grammarly's writing suggestions, work best. " +
                "Click the puzzle piece in the header to open an extension's own window (for example to sign in to Grammarly) for the app you have open. " +
                "AppDock uses Microsoft Edge's engine, which doesn't support every Chrome extension feature, so a few extensions may only partly work.", 12.5, "SubText", wrap: true);
            note.Margin = new Thickness(0, 4, 0, 6);
            c.Children.Add(note);
        }

        static FrameworkElement ExtIcon(ImageSource src)
        {
            var b = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1) };
            b.SetResourceReference(Border.BackgroundProperty, "Surface2");
            b.SetResourceReference(Border.BorderBrushProperty, "Line");
            b.Child = src != null
                ? new Image { Source = src, Width = 24, Height = 24 }
                : (UIElement)Ui.Glyph("\uEA86", 16, "SubText");
            if (b.Child is TextBlock tb) { tb.HorizontalAlignment = HorizontalAlignment.Center; tb.VerticalAlignment = VerticalAlignment.Center; }
            return b;
        }

        void ShowReloadHint() { /* pages pick changes up on their next load; the Reload button does it now */ }

        void ReloadAllApps()
        {
            foreach (var v in views) { try { v.Web?.CoreWebView2?.Reload(); } catch { } }
        }

        async Task AddExtension(Func<ExtensionConfig> install)
        {
            ExtensionConfig cfg;
            try { cfg = install(); }
            catch (Exception ex) { Dialog.Info(this, "Couldn't add the extension", ex.Message); return; }
            settings.Extensions.RemoveAll(x => x.Id == cfg.Id);
            settings.Extensions.Add(cfg);
            settings.Save();
            await SyncExtensionsEverywhere();
            ShowSettings("Extensions");
            if (Dialog.Confirm(this, $"{cfg.Name} added", "It's now in all your apps. Reload them so it starts working right away?", "Reload apps"))
                ReloadAllApps();
        }

        void AddExtensionFromFolder()
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose the extension folder (the one with manifest.json)", UseDescriptionForTitle = true };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            _ = AddExtension(() => ExtensionStore.Install(dlg.SelectedPath, null, "a folder"));
        }

        void ShowBrowserExtensionPicker()
        {
            var list = ExtensionStore.ScanBrowsers();
            var p = PageBody("Add from Chrome or Edge", "Extensions installed in your browsers on this PC. Choose one to add it to all your apps.");
            var back = Ui.Btn("Back", () => ShowSettings("Extensions"), "Ghost", "\uE72B");
            back.HorizontalAlignment = HorizontalAlignment.Left;
            p.Children.Insert(0, back);

            var box = Ui.Input("", 420);
            var search = Ui.Search(box, "Search extensions");
            search.Margin = new Thickness(0, 6, 0, 14);
            p.Children.Add(search);
            var card = Ui.Card(p);
            var holder = new StackPanel();
            card.Children.Add(holder);

            void Fill()
            {
                holder.Children.Clear();
                var q = box.Text.Trim();
                var items = list.Where(x => q == "" || x.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
                if (items.Count == 0) { holder.Children.Add(Ui.Text(list.Count == 0 ? "No extensions found in Chrome or Edge." : "No matches.", 13, "SubText")); return; }
                bool first = true;
                foreach (var f in items)
                {
                    var g = new Grid { Margin = new Thickness(0, 10, 0, 10) };
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.ColumnDefinitions.Add(new ColumnDefinition());
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.Children.Add(ExtIcon(ExtensionStore.Icon(f.IconPath)));
                    var info = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
                    info.Children.Add(Ui.Text(f.Name, 13.5, "Text", FontWeights.SemiBold));
                    info.Children.Add(Ui.Text($"Version {f.Version} · {f.Source}", 11.5, "SubText"));
                    Grid.SetColumn(info, 1);
                    g.Children.Add(info);
                    FrameworkElement action;
                    if (settings.Extensions.Any(x => x.Id == f.Id)) action = Ui.Chip("Added");
                    else
                    {
                        var ff = f;
                        action = Ui.Btn("Add", () => _ = AddExtension(() => ExtensionStore.Install(ff.Path, ff.Id, ff.Source)), "PrimaryBtn", "\uE710");
                    }
                    action.VerticalAlignment = VerticalAlignment.Center;
                    Grid.SetColumn(action, 2);
                    g.Children.Add(action);
                    if (!first)
                    {
                        var sep = new Border { Height = 1 };
                        sep.SetResourceReference(Border.BackgroundProperty, "Line");
                        holder.Children.Add(sep);
                    }
                    first = false;
                    holder.Children.Add(g);
                }
            }
            box.TextChanged += (o, e) => Fill();
            Fill();
            ShowPage("Settings", "\uE713", Scroll(p));
        }
    }
}
