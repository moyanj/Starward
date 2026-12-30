using Microsoft.Extensions.Logging;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using Starward.GameInstall;
using Starward.GameInstall.HotUpdate;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;


namespace Starward.Features.GameInstall;

public sealed partial class CutsceneResourceWindow : WindowBase
{

    private readonly ILogger<GameLauncherSettingDialog> _logger = AppConfig.GetLogger<GameLauncherSettingDialog>();

    private readonly HoYoPlayService _hoyoPlayService = AppConfig.GetService<HoYoPlayService>();

    private readonly GameInstallService _gameInstallService = AppConfig.GetService<GameInstallService>();


    public GameId CurrentGameId { get; }


    public CutsceneResourceWindow(GameId currentGameId)
    {
        CurrentGameId = currentGameId;
        InitializeComponent();
        InitializeWindow();
    }



    private void InitializeWindow()
    {
        AppWindow.TitleBar.ExtendsContentIntoTitleBar = true;
        Title = Lang.GameLauncherSettingDialog_CutsceneResourceManagement;
        RootGrid.RequestedTheme = ShouldAppsUseDarkMode() ? ElementTheme.Dark : ElementTheme.Light;
        AdaptTitleBarButtonColorToActuallTheme();
        SetIcon();
#if WINDOWS
        DisplayArea display = DisplayArea.GetFromWindowId(MainWindowId, DisplayAreaFallback.Nearest);
        int height = (int)(display.WorkArea.Height / UIScale * 0.9);
        CenterInScreen(624, Math.Min(height, 1000));
#else
        AppWindow.Resize(new Windows.Graphics.SizeInt32 { Width = 624, Height = 900 });
#endif
    }



    public override void Show()
    {
        base.Show();
#if !WINDOWS
        // X11 must map the native window before client-side placement.
        CenterInScreen();
#endif
    }



    private CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();

    private CancellationToken CloseCancellationToken => _cancellationTokenSource.Token;

    private string _gameInstallPath;


    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _gameInstallPath = GameLauncherService.GetGameInstallPath(CurrentGameId)!;
            if (string.IsNullOrWhiteSpace(_gameInstallPath))
            {
                Close();
                return;
            }
            await webview.EnsureCoreWebView2Async();
#if WINDOWS
            webview.CoreWebView2.Profile.PreferredColorScheme = ShouldAppsUseDarkMode() ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
            webview.CoreWebView2.WebResourceRequested += CoreWebView2_WebResourceRequested;
            webview.CoreWebView2.AddWebResourceRequestedFilter("https://starward.local/*", CoreWebView2WebResourceContext.All);
#else
            webview.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
            webview.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
#endif
            var branch = await _hoyoPlayService.GetGameBranchAsync(CurrentGameId, CloseCancellationToken);
            string rel = CurrentGameId.GameBiz.IsChinaServer() ? "CNRELWin" : "OSRELWin";
            string lang = LanguageUtil.FilterLanguage(CultureInfo.CurrentUICulture.Name);
            string url = $"https://starward-static.scighost.com/game-assets/genshin/cutscene/index.html?version={rel}{branch?.Main.Tag}&lang={lang}";
            webview.CoreWebView2.Navigate(url);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Initialize cutscene resource manage window.");
            Close();
        }
    }



    private void RootGrid_Unloaded(object sender, RoutedEventArgs e)
    {
        try
        {
            RootGrid.Loaded -= RootGrid_Loaded;
            RootGrid.Unloaded -= RootGrid_Unloaded;
#if WINDOWS
            webview.CoreWebView2.WebResourceRequested -= CoreWebView2_WebResourceRequested;
#else
            webview.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
            webview.CoreWebView2.NavigationCompleted -= CoreWebView2_NavigationCompleted;
#endif
            _cancellationTokenSource.Cancel();
            if (_progress is not null && _progress.State is not RunnerState.Stop and not RunnerState.Finish)
            {
                _ = _gameInstallService.StopTaskAsync(_progress);
            }
        }
        catch { }
    }



    private const string CNVideoPath = "YuanShen_Data/StreamingAssets/VideoAssets/StandaloneWindows64";

    private const string OSVideoPath = "GenshinImpact_Data/StreamingAssets/VideoAssets/StandaloneWindows64";

    private const string CorsHeaders = """
        Access-Control-Allow-Origin: *
        Access-Control-Allow-Methods: GET, POST, OPTIONS
        Access-Control-Allow-Headers: Content-Type
        Access-Control-Max-Age: 600
        Cache-Control: no-store
        """;

    private const string JsonHeaders = """
        Access-Control-Allow-Origin: *
        Access-Control-Allow-Methods: GET, POST, OPTIONS
        Access-Control-Allow-Headers: Content-Type
        Access-Control-Max-Age: 600
        Cache-Control: no-store
        Content-Type: application/json
        """;



#if !WINDOWS
    private bool _linuxBridgeInstalled;

    private static readonly string[] AllowedCutscenePageHosts = ["starward-static.scighost.com"];
    private const int MaxBridgeRequestId = 1_000_000;
    private const int MaxBridgeRequestBodyLength = 64 * 1024;

    private async void CoreWebView2_NavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        if (!args.IsSuccess || _linuxBridgeInstalled || !IsCutscenePageSource(sender.Source))
        {
            return;
        }

        _linuxBridgeInstalled = true;
        try
        {
            await Task.Delay(500, CloseCancellationToken);
            await sender.ExecuteScriptAsync("""
                (() => {
                    const originalFetch = window.fetch.bind(window);
                    const pending = new Map();
                    let nextId = 0;
                    window.__starwardBridgeResolve = (id, body) => {
                        const resolve = pending.get(id);
                        if (!resolve) return;
                        pending.delete(id);
                        resolve(new Response(body, { status: 200, headers: { 'Content-Type': 'application/json' } }));
                    };
                    window.fetch = (input, init) => {
                        const url = typeof input === 'string' ? input : input.url;
                        if (!url.startsWith('https://starward.local/api/cutscene/')) return originalFetch(input, init);
                        const request = new Request(input, init);
                        const id = ++nextId;
                        return request.clone().text().then(body => new Promise((resolve, reject) => {
                            pending.set(id, resolve);
                            try {
                                window.webkit.messageHandlers.unoWebView.postMessage(JSON.stringify({
                                    id,
                                    path: new URL(request.url).pathname,
                                    method: request.method,
                                    body
                                }));
                            } catch (error) {
                                pending.delete(id);
                                reject(error);
                            }
                        }));
                    };
                    const retryTimer = setInterval(() => {
                        const retry = [...document.querySelectorAll('button')]
                            .find(button => button.innerText.trim().toLowerCase() === 'retry');
                        if (retry) {
                            clearInterval(retryTimer);
                            retry.click();
                        }
                    }, 200);
                    setTimeout(() => clearInterval(retryTimer), 10000);
                })();
                """);
        }
        catch (OperationCanceledException) when (CloseCancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Install Linux cutscene WebView bridge.");
        }
    }



    private async void CoreWebView2_WebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        int id = 0;
        try
        {
            if (!IsCutscenePageSource(sender.Source))
            {
                _logger.LogWarning("Ignore cutscene WebView message from an untrusted source: {Source}", sender.Source);
                return;
            }

            using JsonDocument document = JsonDocument.Parse(args.TryGetWebMessageAsString());
            JsonElement request = document.RootElement;
            if (request.ValueKind is not JsonValueKind.Object)
            {
                throw new JsonException("The cutscene WebView message must be a JSON object.");
            }
            id = request.GetProperty("id").GetInt32();
            if (id is <= 0 or > MaxBridgeRequestId)
            {
                throw new JsonException("The cutscene WebView message id is outside the allowed range.");
            }
            string path = request.GetProperty("path").GetString() ?? string.Empty;
            string method = request.GetProperty("method").GetString() ?? string.Empty;
            string body = request.TryGetProperty("body", out JsonElement bodyElement) ? bodyElement.GetString() ?? string.Empty : string.Empty;
            if (body.Length > MaxBridgeRequestBodyLength)
            {
                throw new JsonException("The cutscene WebView request body exceeds the allowed size.");
            }

            string response;
            if (path == "/api/cutscene/listfile" && method == "GET")
            {
                string folder = Path.Combine(_gameInstallPath, CurrentGameId.GameBiz.IsChinaServer() ? CNVideoPath : OSVideoPath);
                string[] files = Directory.Exists(folder)
                    ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Where(static name => name is not null).ToArray()!
                    : [];
                response = JsonSerializer.Serialize(files);
            }
            else if (path == "/api/cutscene/progress" && method == "GET")
            {
                response = Encoding.UTF8.GetString(GetProgress().ToBytes());
            }
            else if (path == "/api/cutscene/update" && method == "POST")
            {
                List<string> files = JsonSerializer.Deserialize<List<string>>(body) ?? [];
                response = Encoding.UTF8.GetString((await UpdateCutsceneAsync(files)).ToBytes());
            }
            else
            {
                response = Encoding.UTF8.GetString(ApiResult.Fail("Unsupported cutscene request.").ToBytes());
            }

            await sender.ExecuteScriptAsync($"window.__starwardBridgeResolve({id}, {JsonSerializer.Serialize(response)});");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Linux cutscene WebMessage request failed.");
            if (id != 0)
            {
                string response = JsonSerializer.Serialize(Encoding.UTF8.GetString(ApiResult.Fail(ex.Message).ToBytes()));
                await sender.ExecuteScriptAsync($"window.__starwardBridgeResolve({id}, {response});");
            }
        }
    }



    private static bool IsCutscenePageSource(string? source)
    {
        return Uri.TryCreate(source, UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && AllowedCutscenePageHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
    }
#endif


    private async void CoreWebView2_WebResourceRequested(CoreWebView2 sender, CoreWebView2WebResourceRequestedEventArgs args)
    {
        using var deferral = args.GetDeferral();
        try
        {
            if (args.Request.Method == "OPTIONS")
            {
                args.Response = sender.Environment.CreateWebResourceResponse(null, 204, "No Content", CorsHeaders);
                return;
            }
            if (args.Request.Uri.StartsWith("https://starward.local/api/cutscene/listfile"))
            {
                List<string> list = new();
                string folder = Path.Combine(_gameInstallPath, CurrentGameId.GameBiz.IsChinaServer() ? CNVideoPath : OSVideoPath);
                if (Directory.Exists(folder))
                {
                    string[] files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
                    list.AddRange(files.Select(Path.GetFileName)!);
                }
                byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(list);
                args.Response = sender.Environment.CreateWebResourceResponse(new ReadOnlyMemoryStream(bytes).AsRandomAccessStream(), 200, "OK", JsonHeaders);
            }

            if (args.Request.Uri.StartsWith("https://starward.local/api/cutscene/update"))
            {
                List<string> list = await JsonSerializer.DeserializeAsync<List<string>>(args.Request.Content.AsStream()) ?? [];
                var result = await UpdateCutsceneAsync(list);
                args.Response = sender.Environment.CreateWebResourceResponse(new ReadOnlyMemoryStream(result.ToBytes()).AsRandomAccessStream(), 200, "OK", JsonHeaders);
            }

            if (args.Request.Uri.StartsWith("https://starward.local/api/cutscene/progress"))
            {
                var result = GetProgress();
                args.Response = sender.Environment.CreateWebResourceResponse(new ReadOnlyMemoryStream(result.ToBytes()).AsRandomAccessStream(), 200, "OK", JsonHeaders);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"CoreWebView2_WebResourceRequested: {args.Request.Uri}");
            var result = ApiResult.Fail(ex.Message);
            args.Response = sender.Environment.CreateWebResourceResponse(new ReadOnlyMemoryStream(result.ToBytes()).AsRandomAccessStream(), 200, "OK", JsonHeaders);
        }
        finally
        {
            deferral.Complete();
        }
    }



    private async Task<ApiResult> UpdateCutsceneAsync(List<string> blockList)
    {
        try
        {
            List<string> validatedBlockList = blockList
                .Where(x => CutscenePathHelper.TryResolve(_gameInstallPath, x, out _, out _))
                .ToList();
            if (validatedBlockList.Count != blockList.Count)
            {
                return ApiResult.Fail("The cutscene selection contains an invalid path.");
            }

            blockList = validatedBlockList;
            _progress = await _gameInstallService.UpdateCutsceneAsync(CurrentGameId, _gameInstallPath, blockList, CloseCancellationToken);
            if (_progress != null)
            {
                return ApiResult.OK(_progress);
            }
            else
            {
                return ApiResult.Fail("ERROR_CANCELLED");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UpdateCutsceneAsync");
            return ApiResult.Fail(ex.Message);
        }
    }


    private GameInstallProgress? _progress;

    private ApiResult GetProgress()
    {
        try
        {
            _progress ??= _gameInstallService.GetGameInstallTask(CurrentGameId);
            if (_progress != null)
            {
                return ApiResult.OK(_progress);
            }
            else
            {
                return ApiResult.Fail("NoProgress");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetProgressAsync");
            return ApiResult.Fail(ex.Message);
        }
    }




    private class ApiResult
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }

        [JsonPropertyName("data")]
        public object? Data { get; set; }

        public static ApiResult OK(object data)
        {
            return new ApiResult
            {
                Success = true,
                Data = data,
            };
        }

        public static ApiResult Fail(string message)
        {
            return new ApiResult { Message = message };
        }

        public byte[] ToBytes()
        {
            return JsonSerializer.SerializeToUtf8Bytes(this);
        }

    }

}
