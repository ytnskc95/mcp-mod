using System.Collections.Concurrent;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Godot;
using HarmonyLib;
using McpMod.FuturePredictor;
using McpMod.McpRewardInjector;
using McpMod.McpRewardInjector.RoomPatches;
using McpMod.McpPlayerManager;
using McpMod.McpShopManager;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

using Logger = MegaCrit.Sts2.Core.Logging.Logger;


namespace McpMod;

[ModInitializer("Initialize")]
public static class McpMod
{
    private static string _version = "0.0.0";
    private static HttpListener? _listener;
    private static Thread? _serverThread;
    private static readonly ConcurrentQueue<Action> _mainThreadQueue = new();
    private static string ModId => "McpMod";

    public static Logger Logger { get; } = new(ModId, LogType.Generic);

    public static void Initialize()
    {
        LoadVersionFromFile();

        try
        {
            // Connect to main thread process frame for action execution
            var tree = (SceneTree)Engine.GetMainLoop();
            tree.Connect(SceneTree.SignalName.ProcessFrame, Callable.From(ProcessMainThreadQueue));

            _listener = new HttpListener();
            _listener.Prefixes.Add("http://localhost:15526/");
            _listener.Start();

            _serverThread = new Thread(ServerLoop)
            {
                IsBackground = true,
                Name = "STS2_MCP_Server"
            };
            _serverThread.Start();

            Logger.Info($"[STS2 MCP] v{_version} server started on http://localhost:15526/");
        }
        catch (Exception ex)
        {
            Logger.Error($"[STS2 MCP] Failed to start: {ex}");
        }

        Harmony harmony = new(ModId);
        
        // Auto-patch annotation-based patches (CardFactory, etc.)
        harmony.PatchAll();
        
        // Manual patches with version-safe method resolution
        RelicFactoryPatches.Apply(harmony);
        MerchantRoomPatches.Apply(harmony);
        CombatRoomPatches.Apply(harmony);
        MerchantInventoryPatches.Apply(harmony);
        
        // Initialize module routes
        PlayerUtils.Initialize();
        RewardRoutes.Initialize();
        FuturePredictorRoutes.Initialize();
        ShopRoutes.Initialize();
        
        ApiRouter.Register("GET", "/",context =>
        {
            WriteJsonResponse(context.Response, new { message = $"Hello from STS2 MCP v{_version}", status = "ok" });
            return Task.CompletedTask;
        });
        
        // Log all registered APIs once at startup
        Logger.Info($"[STS2 MCP] Registered {ApiRouter._routes.Count} API route(s):");
        foreach (var key in ApiRouter._routes.Keys.OrderBy(k => k))
        {
            Logger.Info($"[STS2 MCP]   {key}");
        }
    }

    private static void LoadVersionFromFile()
    {
        try
        {
            var location = Assembly.GetExecutingAssembly().Location;
            var directory = Path.GetDirectoryName(location) ?? AppContext.BaseDirectory;
            var path = Path.Combine(directory, "McpMod.json");

            if (File.Exists(path))
            {
                var json = File.ReadAllText(path, Encoding.UTF8);

                // 使用 JsonDocument 直接解析 version
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("version", out var versionElement))
                {
                    _version = versionElement.GetString() ?? "0.0.0";
                    Logger.Info($"McpMod Version loaded: {_version}");
                }
            }
            else
            {
                Logger.Info("McpMod.json not found. Using default version.");
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"McpMod Exception while reading version: {ex}");
        }
    }

    private static void ProcessMainThreadQueue()
    {
        var processed = 0;
        while (_mainThreadQueue.TryDequeue(out var action) && processed < 10)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Logger.Error($"[STS2 MCP] Main thread action error: {ex}");
            }

            processed++;
        }
    }

    private static Task<T> RunOnMainThread<T>(Func<T> func)
    {
        var tcs = new TaskCompletionSource<T>();
        _mainThreadQueue.Enqueue(() =>
        {
            try
            {
                tcs.SetResult(func());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        return tcs.Task;
    }

    private static Task RunOnMainThread(Action action)
    {
        var tcs = new TaskCompletionSource<bool>();
        _mainThreadQueue.Enqueue(() =>
        {
            try
            {
                action();
                tcs.SetResult(true);
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        return tcs.Task;
    }

    private static void ServerLoop()
    {
        while (_listener?.IsListening == true)
            try
            {
                var context = _listener.GetContext();
                // Handle each request asynchronously so we don't block the listener
                ThreadPool.QueueUserWorkItem(_ => HandleRequest(context));
            }
            catch (HttpListenerException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
    }

    private static void HandleRequest(HttpListenerContext context)
    {
        var request = context.Request;
        var response = context.Response;
        response.Headers.Add("Access-Control-Allow-Origin", "*");
        response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
        response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

        if (request.HttpMethod == "OPTIONS")
        {
            response.StatusCode = 204;
            response.Close();
            return;
        }

        try
        {
            // 查全局路由表
            var task = RunOnMainThread(() =>
                {
                    // Logger.Info($"[STS2 MCP] {request.HttpMethod} {request.Url?.AbsolutePath}");
                    // return ApiRouter.RouteAsync(context).GetAwaiter().GetResult();
                    return ApiRouter.RouteAsync(context).GetAwaiter().GetResult();
                }
            );
            var handled = task.GetAwaiter().GetResult();
            if (!handled)
            {
                response.StatusCode = 404;
                WriteJsonResponse(response, new { status = "error", message = "Not found" });
            }
        }
        catch (Exception ex)
        {
            response.StatusCode = 500;
            WriteJsonResponse(response, new { status = "error", message = ex.Message });
        }
        finally
        {
            response.Close();
        }
    }

    public static void WriteJsonResponse(HttpListenerResponse response, object data)
    {
        try
        {
            response.ContentType = "application/json";
            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            var buffer = Encoding.UTF8.GetBytes(json);
            response.ContentLength64 = buffer.Length;
            response.OutputStream.Write(buffer, 0, buffer.Length);
        }
        catch (Exception ex)
        {
            Logger.Error($"[STS2 MCP] Error writing response: {ex}");
        }
    }
}


public static class ApiRouter
{
    public static readonly ConcurrentDictionary<string, Func<HttpListenerContext, Task>> _routes
        = new ();

    private static string MakeKey(string method, string path) => $"{method.ToUpper()}:{path.ToLower().TrimStart('/')}";
    
    public static void Register(string method, string path, Func<HttpListenerContext, Task> handler)
    {
        var key = MakeKey(method, path);
        _routes[key] = handler;
    }
    
    public static async Task<bool> RouteAsync(HttpListenerContext context)
    {
        var key = MakeKey(context.Request.HttpMethod, context.Request.Url?.AbsolutePath ?? "/");
        if (_routes.TryGetValue(key, out var handler))
        {
            await handler(context);
            return true;
        }
        return false;
    }
}

