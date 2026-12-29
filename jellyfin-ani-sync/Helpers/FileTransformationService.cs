// Modified by Marf4h (JellyFin-Ani-FORKSync) on 2026-12-29 (GPL-3.0-only)
#nullable enable
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace jellyfin_ani_sync.Helpers {
    /// <summary>
    /// Payload passed by Jellyfin File Transformation callback.
    /// </summary>
    public sealed class FileTransformationPatchPayload {
        [JsonPropertyName("contents")]
        [JsonProperty("contents")]
        public string Contents { get; set; } = string.Empty;
    }

    /// <summary>
    /// Callback invoked by Jellyfin File Transformation when serving index.html.
    /// </summary>
    public static class FileTransformationCallback {
        private const string ScriptMarker = "data-anisync-override-btn";
        private const string ScriptTag = "<script defer src=\"../AniSync/override-button.js\" data-anisync-override-btn=\"1\"></script>";

        public static string TransformIndexHtml(FileTransformationPatchPayload? payload) {
            string contents = payload?.Contents ?? string.Empty;
            if (string.IsNullOrEmpty(contents) || contents.Contains(ScriptMarker, StringComparison.Ordinal)) {
                return contents;
            }

            const string closingBody = "</body>";
            int bodyIndex = contents.LastIndexOf(closingBody, StringComparison.OrdinalIgnoreCase);
            if (bodyIndex >= 0 && contents.Contains("</html>", StringComparison.OrdinalIgnoreCase)) {
                return contents.Insert(bodyIndex, ScriptTag);
            }

            return contents;
        }
    }

    /// <summary>
    /// Registers the index.html script injection with Jellyfin.Plugin.FileTransformation via reflection if installed.
    /// </summary>
    public sealed class FileTransformationHostedService : IHostedService {
        private static readonly Guid TransformationId = Guid.Parse("a7e3c4b2-9f1d-4e8a-b6c1-3d5f7a9e0b12");
        private readonly ILogger<FileTransformationHostedService> _logger;

        public FileTransformationHostedService(ILogger<FileTransformationHostedService> logger) {
            _logger = logger;
        }

        public Task StartAsync(CancellationToken cancellationToken) {
            TryRegisterTransformation();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) {
            return Task.CompletedTask;
        }

        private void TryRegisterTransformation() {
            try {
                Assembly? fileTransformationAssembly = AssemblyLoadContext.All
                    .SelectMany(context => context.Assemblies)
                    .FirstOrDefault(assembly => string.Equals(assembly.GetName().Name, "Jellyfin.Plugin.FileTransformation", StringComparison.OrdinalIgnoreCase));

                if (fileTransformationAssembly == null) {
                    _logger.LogInformation("Jellyfin.Plugin.FileTransformation is not loaded; skipping series-page shortcut script registration.");
                    return;
                }

                Type? pluginInterfaceType = fileTransformationAssembly.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface");
                MethodInfo? registerMethod = pluginInterfaceType?.GetMethod("RegisterTransformation", BindingFlags.Public | BindingFlags.Static);
                if (registerMethod == null) {
                    _logger.LogWarning("Jellyfin.Plugin.FileTransformation.PluginInterface.RegisterTransformation was not found.");
                    return;
                }

                var payload = new JObject {
                    ["id"] = TransformationId,
                    ["fileNamePattern"] = "index.html",
                    ["callbackAssembly"] = typeof(FileTransformationCallback).Assembly.FullName,
                    ["callbackClass"] = typeof(FileTransformationCallback).FullName,
                    ["callbackMethod"] = nameof(FileTransformationCallback.TransformIndexHtml)
                };

                Type? paramType = registerMethod.GetParameters().FirstOrDefault()?.ParameterType;
                object? argument = paramType == typeof(JObject)
                    ? payload
                    : paramType?.GetMethod("Parse", new[] { typeof(string) })?.Invoke(null, new object[] { payload.ToString(Formatting.None) });

                if (argument == null) {
                    _logger.LogWarning("Could not construct compatible payload argument for RegisterTransformation.");
                    return;
                }

                registerMethod.Invoke(null, new[] { argument });
                _logger.LogInformation("Registered Ani-Sync series-page override shortcut with File Transformation.");
            } catch (Exception ex) {
                _logger.LogWarning(ex, "Failed to register index.html transformation with File Transformation.");
            }
        }
    }
}
