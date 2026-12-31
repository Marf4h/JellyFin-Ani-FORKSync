using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using jellyfin_ani_sync;
using jellyfin_ani_sync.Api;
using jellyfin_ani_sync.Configuration;
using jellyfin_ani_sync.Helpers;
using jellyfin_ani_sync.Interfaces;
using jellyfin_ani_sync.Models;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;

namespace jellyfin_ani_sync_unit_tests;

[NonParallelizable]
public class ApiAuthenticationTests {
    private Plugin _plugin = null!;
    private Mock<IServerApplicationHost> _serverApplicationHost = null!;

    [SetUp]
    public void Setup() {
        var appPaths = new Mock<IApplicationPaths>();
        string testDataPath = TestContext.CurrentContext.WorkDirectory;
        appPaths.SetupGet(paths => paths.ProgramDataPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.WebPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.ProgramSystemPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.DataPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.ImageCachePath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.PluginsPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.PluginConfigurationsPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.LogDirectoryPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.ConfigurationDirectoryPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.SystemConfigurationFilePath).Returns(Path.Combine(testDataPath, "system.xml"));
        appPaths.SetupGet(paths => paths.CachePath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.TempDirectory).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.VirtualDataPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.TrickplayPath).Returns(testDataPath);
        appPaths.SetupGet(paths => paths.BackupPath).Returns(testDataPath);
        var serializer = new Mock<IXmlSerializer>();
        serializer.Setup(xmlSerializer => xmlSerializer.DeserializeFromFile(typeof(PluginConfiguration), It.IsAny<string>()))
            .Returns(new PluginConfiguration());
        _plugin = new Plugin(appPaths.Object, new Mock<IServerConfigurationManager>().Object, serializer.Object);
        _plugin.PluginConfiguration.ProviderApiAuth = new[] {
            new ProviderApiAuth { Name = ApiName.Mal, ClientId = "client id&value", ClientSecret = "client secret" }
        };
        _plugin.PluginConfiguration.UserConfig = Array.Empty<UserConfig>();
        _plugin.PluginConfiguration.callbackUrl = string.Empty;
        _plugin.PluginConfiguration.callbackRedirectUrl = string.Empty;
        _plugin.PluginConfiguration.authenticationLinkExpireTimeMinutes = 1440;

        _serverApplicationHost = new Mock<IServerApplicationHost>();
        _serverApplicationHost.SetupGet(host => host.ListenWithHttps).Returns(false);
        _serverApplicationHost.SetupGet(host => host.HttpPort).Returns(8096);
    }

    [Test]
    public async Task MalAuthorizeAndTokenUseSameEncodedRedirectAndFreshPkceVerifier() {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.LocalIpAddress = IPAddress.Loopback;
        var contextAccessor = new Mock<IHttpContextAccessor>();
        contextAccessor.SetupGet(accessor => accessor.HttpContext).Returns(httpContext);
        var handler = new CapturingHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest) {
            Content = new StringContent("invalid_grant")
        });
        var httpClientFactory = CreateHttpClientFactory(handler);
        var providerAuth = new ProviderApiAuth { Name = ApiName.Mal, ClientId = "client id&value", ClientSecret = "secret" };
        var firstAuth = CreateAuthentication(memoryCache, httpClientFactory, contextAccessor.Object, providerAuth, "https://jellyfin.example/base///");
        var firstUrl = firstAuth.BuildAuthorizeRequestUrl(Guid.NewGuid());
        var firstParameters = ParseQuery(new Uri(firstUrl).Query);
        Assert.That(firstUrl, Does.Contain("client_id=client%20id%26value"));
        Assert.That(firstUrl, Does.Contain("redirect_uri=https%3A%2F%2Fjellyfin.example%2Fbase%2FAniSync%2FauthCallback"));

        var storedState = memoryCache.Get<StoredState>(firstParameters["state"]);
        Assert.That(storedState, Is.Not.Null);
        Assert.That(storedState!.RedirectUri, Is.EqualTo("https://jellyfin.example/base/AniSync/authCallback"));
        Assert.That(storedState.CodeVerifier, Is.EqualTo(firstParameters["code_challenge"]));
        Assert.That(storedState.CodeVerifier, Has.Length.EqualTo(128));

        var secondParameters = ParseQuery(new Uri(firstAuth.BuildAuthorizeRequestUrl(Guid.NewGuid())).Query);
        Assert.That(secondParameters["code_challenge"], Is.Not.EqualTo(storedState.CodeVerifier));

        Assert.CatchAsync<Exception>(async () => await firstAuth.GetToken(
            storedState.UserId,
            "authorization code",
            redirectUri: storedState.RedirectUri,
            codeVerifier: storedState.CodeVerifier));
        Assert.That(handler.LastRequestUri!.AbsolutePath, Is.EqualTo("/v1/oauth2/token"));
        Assert.That(handler.LastRequestBody, Does.Contain("redirect_uri=https%3A%2F%2Fjellyfin.example%2Fbase%2FAniSync%2FauthCallback"));
        Assert.That(handler.LastRequestBody, Does.Contain($"code_verifier={Uri.EscapeDataString(storedState.CodeVerifier)}"));
    }

    [Test]
    public void WhitespaceCallbackUrlUsesLocalCallbackWithoutDuplicateSlash() {
        _plugin.PluginConfiguration.callbackUrl = " \t ";
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var contextAccessor = new Mock<IHttpContextAccessor>();
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.LocalIpAddress = IPAddress.Loopback;
        contextAccessor.SetupGet(accessor => accessor.HttpContext).Returns(httpContext);
        var auth = CreateAuthentication(
            memoryCache,
            CreateHttpClientFactory(new CapturingHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest))),
            contextAccessor.Object,
            new ProviderApiAuth { Name = ApiName.Mal, ClientId = "client", ClientSecret = "secret" });

        var parameters = ParseQuery(new Uri(auth.BuildAuthorizeRequestUrl(Guid.NewGuid())).Query);
        Assert.That(parameters["redirect_uri"], Is.EqualTo("http://127.0.0.1:8096/AniSync/authCallback"));
    }

    [Test]
    public async Task AuthCallbackAwaitsTokenFailureAndConsumesState() {
        _plugin.PluginConfiguration.callbackRedirectUrl = "https://after-auth.example/";
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var handler = new CapturingHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest) {
            Content = new StringContent("invalid_grant")
        });
        var httpClientFactory = CreateHttpClientFactory(handler);
        var contextAccessor = new Mock<IHttpContextAccessor>();
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.LocalIpAddress = IPAddress.Loopback;
        contextAccessor.SetupGet(accessor => accessor.HttpContext).Returns(httpContext);
        var state = MemoryCacheHelper.GenerateState(memoryCache, Guid.NewGuid(), ApiName.Mal,
            "http://127.0.0.1:8096/AniSync/authCallback", ApiAuthentication.GeneratePkce());
        var controller = CreateController(memoryCache, httpClientFactory, contextAccessor.Object, httpContext);

        var result = await controller.AuthCallback("bad-code", state);
        Assert.That(result, Is.TypeOf<ObjectResult>());
        Assert.That(((ObjectResult)result).StatusCode, Is.EqualTo(500));
        Assert.That(((ObjectResult)result).Value!.ToString(), Does.Contain("invalid_grant"));
        Assert.That(handler.LastRequestBody, Does.Contain("redirect_uri=http%3A%2F%2F127.0.0.1%3A8096%2FAniSync%2FauthCallback"));

        var reusedStateResult = await controller.AuthCallback("bad-code", state);
        Assert.That(reusedStateResult, Is.TypeOf<BadRequestObjectResult>());

        const string expiredState = "expired-state";
        memoryCache.Set(expiredState, new StoredState { ApiName = ApiName.Mal, UserId = Guid.NewGuid() }, DateTimeOffset.UtcNow.AddMinutes(-1));
        var expiredStateResult = await controller.AuthCallback("bad-code", expiredState);
        Assert.That(expiredStateResult, Is.TypeOf<BadRequestObjectResult>());
    }

    [TestCase(0)]
    [TestCase(-10)]
    public void GenerateStateUsesOneDayFallbackForNonPositiveExpiry(long configuredMinutes) {
        _plugin.PluginConfiguration.authenticationLinkExpireTimeMinutes = configuredMinutes;
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        var state = MemoryCacheHelper.GenerateState(memoryCache, Guid.NewGuid(), ApiName.Mal);

        Assert.That(memoryCache.TryGetValue(state, out StoredState? storedState), Is.True);
        Assert.That(storedState, Is.Not.Null);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void MissingRefreshTokenPreservesExistingValue(string? responseRefreshToken) {
        var userApiAuth = new UserApiAuth { RefreshToken = "existing-refresh-token" };

        ApiAuthentication.SetRefreshTokenIfProvided(userApiAuth, responseRefreshToken);

        Assert.That(userApiAuth.RefreshToken, Is.EqualTo("existing-refresh-token"));
    }

    private ApiAuthentication CreateAuthentication(
        IMemoryCache memoryCache,
        IHttpClientFactory httpClientFactory,
        IHttpContextAccessor contextAccessor,
        ProviderApiAuth providerAuth,
        string? redirectUrl = null) =>
        new(ApiName.Mal, httpClientFactory, _serverApplicationHost.Object, contextAccessor,
            NullLoggerFactory.Instance, memoryCache, new Mock<IAsyncDelayer>().Object, providerAuth, redirectUrl);

    private AniSyncController CreateController(IMemoryCache memoryCache, IHttpClientFactory httpClientFactory,
        IHttpContextAccessor contextAccessor, HttpContext httpContext) {
        var controller = new AniSyncController(httpClientFactory, NullLoggerFactory.Instance,
            _serverApplicationHost.Object, contextAccessor, null!, null!, null!, null!, memoryCache);
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        return controller;
    }

    private static IHttpClientFactory CreateHttpClientFactory(HttpMessageHandler handler) {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(clientFactory => clientFactory.CreateClient(It.IsAny<string>())).Returns(new HttpClient(handler));
        return factory.Object;
    }

    private static Dictionary<string, string> ParseQuery(string query) => query.TrimStart('?')
        .Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(pair => pair.Split('=', 2))
        .ToDictionary(pair => Uri.UnescapeDataString(pair[0]), pair => Uri.UnescapeDataString(pair[1]));

    private sealed class CapturingHandler : HttpMessageHandler {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responseFactory;

        public CapturingHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) => _responseFactory = responseFactory;

        public Uri? LastRequestUri { get; private set; }
        public string LastRequestBody { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
            LastRequestUri = request.RequestUri;
            if (request.Content != null) LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            return _responseFactory(request);
        }
    }
}
