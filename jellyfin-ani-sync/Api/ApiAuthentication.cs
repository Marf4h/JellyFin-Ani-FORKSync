#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using jellyfin_ani_sync.Api.Simkl;
using jellyfin_ani_sync.Configuration;
using jellyfin_ani_sync.Helpers;
using jellyfin_ani_sync.Interfaces;
using jellyfin_ani_sync.Models;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace jellyfin_ani_sync.Api {
    public class ApiAuthentication {
        private ApiName _provider;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<ApiAuthentication> _logger;
        private readonly string _authApiUrl;
        private readonly string _redirectUrl;
        private readonly ProviderApiAuth _providerApiAuth;
        private readonly IMemoryCache  _memoryCache;
        private readonly IAsyncDelayer _delayer;

        public ApiAuthentication(ApiName provider, IHttpClientFactory httpClientFactory, IServerApplicationHost serverApplicationHost, IHttpContextAccessor httpContextAccessor, ILoggerFactory loggerFactory, IMemoryCache memoryCache, IAsyncDelayer delayer, ProviderApiAuth? overrideProviderApiAuth = null, string? overrideRedirectUrl = null) {
            _provider = provider;

            switch (provider) {
                case ApiName.Mal:
                    _authApiUrl = "https://myanimelist.net/v1/oauth2";
                    break;
                case ApiName.AniList:
                    _authApiUrl = "https://anilist.co/api/v2/oauth";
                    break;
                case ApiName.Kitsu:
                    _authApiUrl = "https://kitsu.io/api/oauth";
                    break;
                case ApiName.Shikimori:
                    _authApiUrl = ProviderHelpers.GetShikimoriDomain() + "oauth";
                    break;
                case ApiName.Simkl:
                    _authApiUrl = "https://simkl.com/oauth";
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(provider), provider, null);
            }
            _authApiUrl = _authApiUrl.TrimEnd('/');

            _httpClientFactory = httpClientFactory;
            _memoryCache = memoryCache;
            _logger = loggerFactory.CreateLogger<ApiAuthentication>();
            _delayer = delayer;
            if (overrideProviderApiAuth != null) {
                _providerApiAuth = overrideProviderApiAuth;
            } else {
                _providerApiAuth = Plugin.Instance?.PluginConfiguration.ProviderApiAuth?.FirstOrDefault(item => item.Name == _provider) ?? throw new NullReferenceException($"No {provider} provider API auth in plugin config");
            }

            var userCallbackUrl = Plugin.Instance?.PluginConfiguration.callbackUrl;
            if (!string.IsNullOrWhiteSpace(overrideRedirectUrl) && overrideRedirectUrl != "local") {
                _redirectUrl = BuildRedirectUrl(overrideRedirectUrl);
            } else {
                if (overrideRedirectUrl is "local" && httpContextAccessor.HttpContext != null) {
                    _redirectUrl = BuildLocalRedirectUrl(serverApplicationHost, httpContextAccessor.HttpContext);
                } else {
                    if (!string.IsNullOrWhiteSpace(userCallbackUrl)) {
                        _redirectUrl = BuildRedirectUrl(userCallbackUrl);
                    } else if (httpContextAccessor.HttpContext != null) {
                        _redirectUrl = BuildLocalRedirectUrl(serverApplicationHost, httpContextAccessor.HttpContext);
                    } else {
                        throw new InvalidOperationException("Could not determine the Ani-Sync authentication callback URL.");
                    }
                }
            }
        }

        private static string BuildRedirectUrl(string baseUrl) => $"{baseUrl.TrimEnd('/')}/AniSync/authCallback";

        private static string BuildLocalRedirectUrl(IServerApplicationHost serverApplicationHost, HttpContext httpContext) {
            string scheme = serverApplicationHost.ListenWithHttps ? "https" : "http";
            string address = httpContext.Connection.LocalIpAddress?.ToString() ?? "localhost";
            int port = serverApplicationHost.ListenWithHttps ? serverApplicationHost.HttpsPort : serverApplicationHost.HttpPort;
            return $"{scheme}://{address}:{port}/AniSync/authCallback";
        }

        public string BuildAuthorizeRequestUrl(Guid userId) {
            if (_provider is not (ApiName.Mal or ApiName.AniList or ApiName.Shikimori or ApiName.Simkl))
                throw new ArgumentOutOfRangeException();

            string? codeVerifier = _provider == ApiName.Mal ? GeneratePkce() : null;
            string state = MemoryCacheHelper.GenerateState(_memoryCache, userId, _provider, _redirectUrl, codeVerifier);
            List<KeyValuePair<string, string>> parameters = new() {
                new("response_type", "code"),
                new("client_id", _providerApiAuth.ClientId),
                new("redirect_uri", _redirectUrl)
            };
            if (codeVerifier != null) parameters.Add(new("code_challenge", codeVerifier));
            parameters.Add(new("state", state));

            string query = string.Join("&", parameters.Select(parameter =>
                $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(parameter.Value)}"));
            return $"{_authApiUrl}/authorize?{query}";
        }

        /// <summary>
        /// Get a new API auth token.
        /// </summary>
        /// <param name="httpClientFactory"></param>
        /// <param name="code">Optional auth code to generate a new token with.</param>
        /// <param name="refreshToken">Optional refresh token to refresh an existing token with.</param>
        public async Task<UserApiAuth> GetToken(Guid userId, string? code = null, string? refreshToken = null, string? redirectUri = null, string? codeVerifier = null) {
            var client = _httpClientFactory.CreateClient(NamedClient.Default);

            HttpContent formUrlEncodedContent;

            if (_provider == ApiName.Kitsu) {
                if (refreshToken != null) {
                    formUrlEncodedContent = new FormUrlEncodedContent(new[] {
                        new KeyValuePair<string, string>("grant_type", "refresh_token"),
                        new KeyValuePair<string, string>("refresh_token", refreshToken)
                    });
                } else {
                    formUrlEncodedContent = new FormUrlEncodedContent(new[] {
                        new KeyValuePair<string, string>("grant_type", "password"),
                        new KeyValuePair<string, string>("username", _providerApiAuth.ClientId),
                        new KeyValuePair<string, string>("password", _providerApiAuth.ClientSecret)
                    });
                }
            } else {
                if (refreshToken != null) {
                    formUrlEncodedContent = new FormUrlEncodedContent(new[] {
                        new KeyValuePair<string, string>("client_id", _providerApiAuth.ClientId),
                        new KeyValuePair<string, string>("client_secret", _providerApiAuth.ClientSecret),
                        new KeyValuePair<string, string>("grant_type", "refresh_token"),
                        new KeyValuePair<string, string>("refresh_token", refreshToken)
                    });
                } else {
                    List<KeyValuePair<string, string>> content = new List<KeyValuePair<string, string>>() {
                        new KeyValuePair<string, string>("client_id", _providerApiAuth.ClientId),
                        new KeyValuePair<string, string>("client_secret", _providerApiAuth.ClientSecret),
                        new KeyValuePair<string, string>("code", code),
                        new KeyValuePair<string, string>("grant_type", "authorization_code"),
                        new KeyValuePair<string, string>("redirect_uri", redirectUri ?? _redirectUrl)
                    };
                    if (_provider == ApiName.Mal) {
                        if (string.IsNullOrWhiteSpace(codeVerifier))
                            throw new InvalidOperationException("The MAL PKCE code verifier is missing for this authorization flow.");
                        content.Add(new KeyValuePair<string, string>("code_verifier", codeVerifier));
                    }

                    if (_provider == ApiName.Simkl) {
                        formUrlEncodedContent = new StringContent(JsonSerializer.Serialize(content.ToDictionary(item => item.Key, item => item.Value)));
                    } else {
                        formUrlEncodedContent = new FormUrlEncodedContent(content.ToArray());
                    }
                }
            }

            if (_provider == ApiName.Shikimori) {
                string? shikimoriAppName = ConfigHelper.GetShikimoriAppName(_logger);
                if (shikimoriAppName == null) return null;
                client.DefaultRequestHeaders.Add("User-Agent", shikimoriAppName);
            }

            await MemoryCacheHelper.CheckRateLimiting(_provider, _logger, _memoryCache, _delayer);
            var response = await client.PostAsync(new Uri($"{(_provider is not ApiName.Simkl ? _authApiUrl : $"{SimklApiCalls.ApiBaseUrl}/oauth")}/token"), formUrlEncodedContent);
            MemoryCacheHelper.CheckResponseHeadersForRateLimiting(response, _logger, _provider, _memoryCache);
            
            if (response.IsSuccessStatusCode) {
                var content = await response.Content.ReadAsStreamAsync();

                StreamReader streamReader = new StreamReader(content);

                TokenResponse tokenResponse = JsonSerializer.Deserialize<TokenResponse>(streamReader.ReadToEnd());

                UserConfig? pluginConfig = Plugin.Instance.PluginConfiguration.UserConfig.FirstOrDefault(item => item.UserId == userId);

                if (pluginConfig != null) {
                    var apiAuth = pluginConfig.UserApiAuth?.FirstOrDefault(item => item.Name == _provider);

                    UserApiAuth newUserApiAuth = new UserApiAuth {
                        Name = _provider,
                        AccessToken = tokenResponse.access_token
                    };

                    if (_provider is ApiName.Mal or ApiName.Kitsu or ApiName.Shikimori)
                        SetRefreshTokenIfProvided(newUserApiAuth, tokenResponse.refresh_token);

                    if (apiAuth != null) {
                        apiAuth.AccessToken = tokenResponse.access_token;
                        if (_provider is ApiName.Mal or ApiName.Kitsu or ApiName.Shikimori)
                            SetRefreshTokenIfProvided(apiAuth, tokenResponse.refresh_token);
                    } else {
                        pluginConfig.AddUserApiAuth(newUserApiAuth);
                    }

                    Plugin.Instance.SaveConfiguration();
                    return newUserApiAuth;
                }

                throw new NullReferenceException("The user you are attempting to authenticate does not exist in the plugins config file");
            }

            throw new AuthenticationException($"Could not retrieve {_provider} token: " + response.StatusCode + " - " + await response.Content.ReadAsStringAsync());
        }

        public static string GeneratePkce() {
            string characters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._~";
            var chars = new char[128];
            for (var x = 0; x < chars.Length; x++) {
                chars[x] = characters[RandomNumberGenerator.GetInt32(characters.Length)];
            }

            return new string(chars);
        }

        internal static void SetRefreshTokenIfProvided(UserApiAuth userApiAuth, string? refreshToken) {
            if (!string.IsNullOrWhiteSpace(refreshToken)) userApiAuth.RefreshToken = refreshToken;
        }
    }

    public class TokenResponse {
        public string access_token { get; set; }
        public string refresh_token { get; set; }
    }
}
