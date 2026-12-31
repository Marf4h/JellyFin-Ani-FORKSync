// Modified by Marf4h (JellyFin-Ani-FORKSync) on 2026-12-29 (GPL-3.0-only)
var PluginConfig = {
    pluginUniqueId: 'c78f11cf-93e6-4423-8c42-d2c255b70e47'
};

export default function (view, params) {
    view.addEventListener('viewshow', async function () {
        var generalFunctionsUrl = ApiClient.getUrl("web/ConfigurationPage", { name: "AniSync_CommonJs" });
        import(generalFunctionsUrl).then(async (generalFunctions) => await initialLoad(generalFunctions, view, params || {}))
    });
}

async function initialLoad(common, view, routeParams) {
    const page = view || document;
    common.setTabs(common.TabGeneral, common.getTabs);
    Dashboard.showLoadingMsg();

    ApiClient.getUsers()
        .then(function (users) {
            common.populateUserList(page, users, '#selectUser');
            loadUserConfiguration(page.querySelector('#selectUser').value);
            setUserAddress(page);
        })
        .catch(error => console.log("Could not populate users list: " + error));

    await setParameters(common, page);
    loadProviderConfiguration(page);
    try {
        await initEpisodeOverrides(page, routeParams);
    } catch (error) {
        console.error("Could not initialize episode overrides:", error);
    }
    Dashboard.hideLoadingMsg();


    page.querySelector('#selectUser')
        .addEventListener('change', function () {
            loadUserConfiguration(page.querySelector('#selectUser').value);
            page.querySelector('#authorizeLink').innerHTML = '';
        });

    page.querySelector('#selectProvider')
        .addEventListener('change', function () {
            loadProviderConfiguration(page);
        });

    page.querySelector('#TemplateConfigForm')
        .addEventListener('submit', async function (e) {
            e.preventDefault();
            await saveUserConfig(common);
            return false;
        });

    const toggleButton = document.getElementById('toggleUserSection');
    const userSection = document.getElementById('userSection');

    toggleButton.addEventListener('click', () => {
        if (userSection.style.display === 'none') {
            userSection.style.display = 'block';
            toggleButton.textContent = 'Hide user section';
        } else {
            userSection.style.display = 'none';
            toggleButton.textContent = 'Manual connect a user';
        }
    });

    page.querySelector('#testAnimeListSaveLocation').onclick = await runTestAnimeListSaveLocation;
    page.querySelector('#generateCallbackUrlButton').onclick = generateCallbackUrl;
    page.querySelector('#authorizeDevice').onclick = (async () => await onAuthorizeButtonClick(common));
    page.querySelector('#testAuthentication').onclick = (() => getUser(common));
    page.querySelector('#deauthenticate').onclick = deauthenticateUser;

    async function runTestAnimeListSaveLocation() {
        document.querySelector('#testAnimeListSaveLocationResponse').innerHTML = "Testing anime list save location..."
        var location = document.querySelector('#animeListSaveLocation').value;
        if (!location) {
            document.querySelector('#testAnimeListSaveLocationResponse').innerHTML = "Error: Save location is empty";
            return;
        }

        var url = ApiClient.getUrl("/AniSync/testAnimeListSaveLocation?saveLocation=" + encodeURIComponent(location));
        await ApiClient.ajax({
            type: 'GET',
            url
        })
            .then((response) => response.json())
            .then((result) => {
                if (result === "") {
                    document.querySelector('#testAnimeListSaveLocationResponse').innerHTML = "Anime list save location is valid! Please remember to save."
                } else {
                    document.querySelector('#testAnimeListSaveLocationResponse').innerHTML = "Error: " + result;
                }
            })
            .catch((error) => {
                Promise.resolve(error).then(async (resolvedError) => {
                    if (typeof (resolvedError) === "string") {
                        return resolvedError;
                    } else {
                        await resolvedError.text().then(error => {
                            document.querySelector('#testAnimeListSaveLocationResponse').innerHTML = "Error: " +  error;
                        });
                    }
                });

                // reset save file path so the user doesn't accidentally save an invalid path
                ApiClient.getPluginConfiguration(PluginConfig.pluginUniqueId).then(function (config) {
                     document.querySelector('#animeListSaveLocation').value = config.animeListSaveLocation ?? '';
                });
            })
    }


    function generateCallbackUrl() {
        const userApiUrl = document.querySelector('#apiUrl').value;
        if (userApiUrl) {
            document.querySelector('#generalCallbackUrlInput').value = userApiUrl + "/AniSync/authCallback"
        } else {
            document.querySelector('#generalCallbackUrlInput').value = PluginConfig.localApiUrl + "/AniSync/authCallback"
        }
    }


    async function onAuthorizeButtonClick(common) {
        document.querySelector('#authorizeClientIdError').innerHTML = "";
        document.querySelector('#authorizeClientSecretError').innerHTML = "";

        var kitsuAuth = document.querySelector('#selectProvider').value === "Kitsu";
        var clientId = document.querySelector('#clientId').value;
        var clientSecret = document.querySelector('#clientSecret').value;
        if (!clientId || !clientSecret) {
            if (!clientId)
                document.querySelector('#authorizeClientIdError').innerHTML = `Error: ${kitsuAuth ? "Username" : "Client ID"} is empty.`;

            if (!clientSecret)
                document.querySelector('#authorizeClientSecretError').innerHTML = `Error: ${kitsuAuth ? "Username" : "Client Secret"} is empty.`;

            return
        }

        // users are unlikely to save after setting client id and secret, so we do it for them
        await saveUserConfig(common, true);
        if (kitsuAuth) {
            var url = ApiClient.getUrl("/AniSync/passwordGrant?provider=Kitsu&userId=" + encodeURIComponent(document.querySelector('#selectUser').value) +
                "&username=" + encodeURIComponent(clientId) +
                "&password=" + encodeURIComponent(clientSecret));
            await ApiClient.ajax({
                type: "GET",
                url
            })
                .then((_) => document.querySelector('#authorizeLinkGenerationNotification').innerHTML = "Authentication successful.")
                .catch((error) => error.text().then(errorText => document.querySelector('#authorizeLinkGenerationNotification').innerHTML = "Error: " + errorText));
        } else {
            var url = ApiClient.getUrl("/AniSync/buildAuthorizeRequestUrl?provider=" + document.querySelector('#selectProvider').value + "&clientId=" + encodeURIComponent(clientId) +
                "&clientSecret=" + encodeURIComponent(clientSecret) +
                "&url=" + encodeURIComponent((document.querySelector('#apiUrl').value ? document.querySelector('#apiUrl').value : "local")) + 
                "&user=" + document.querySelector('#selectUser').value);
            await ApiClient.ajax({
                type: "GET",
                url
            })
                .then((response) => response.json())
                .catch((_) => document.querySelector('#authorizeLinkGenerationNotification').innerHTML = "Error: Could not generate authorize link. Check the logs for more information.")
                .then((json) => document.querySelector('#authorizeLink').innerHTML = json);
        }
    }

    async function getUser(common) {
        document.querySelector('#getUserResponse').innerHTML = "Testing authentication.. this can take some time."
        if (document.querySelector('#selectProvider').value === "Annict")
            saveUserConfig(common, false);
        var url = ApiClient.getUrl("/AniSync/user?apiName=" + document.querySelector('#selectProvider').value +
            "&userId=" + encodeURIComponent(document.querySelector('#selectUser').value));
        await ApiClient.ajax({
            type: "GET",
            url
        })
            .then(function (response) {
                if (response.ok) {
                    return response.json()
                        .then(function (json) {
                            var userResponseElement = document.querySelector('#getUserResponse');
                            if (json.name) {
                                return userResponseElement.innerHTML = "Thank you for authenticating " + json.name + ".";
                            } else {
                                return userResponseElement.innerHTML = "Thank you for authenticating."
                            }
                        });
                } else {
                    document.querySelector('#getUserResponse').innerHTML = "Test returned an error - try authenticating again or check the logs for a detailed error reason."
                }
            }).catch(function (error) {
                error.text().then(errorText => document.querySelector('#getUserResponse').innerHTML = "Test returned an error: " + errorText + "; try authenticating again or check the logs for a detailed error reason.")
            });
    }

    async function setParameters(common, page) {
        var url = ApiClient.getUrl("/AniSync/parameters");
        await ApiClient.ajax({type: 'GET', url})
            .then(function (response) {
                if (response.ok) {
                    return response.json()
                        .then(function (json) {
                            setLocalApiUrl(page, json.https, json.localIpAddress, json.localPort);
                            common.setProviderSelection(page, json.providerList, '#selectProvider');
                            setCallbackRedirectUrlInputDescription(json.localIpAddress, json.localPort);
                        });
                } else {
                    page.querySelector('#localApiUrl').innerHTML = "Could not fetch local URL.";
                }
            });
    }

    async function deauthenticateUser() {
        var url = ApiClient.getUrl(`/AniSync/deauthenticate?user=${encodeURIComponent(document.querySelector('#selectUser').value)}&apiName=${encodeURIComponent(document.querySelector('#selectProvider').value)}`);
        await ApiClient.ajax({ type: "GET", url })
            .then((response) => {
                if (response.ok) {
                    page.querySelector('#deauthenticateResponse').innerHTML = "Successfully deauthenticated user.";
                } else {
                    page.querySelector('#deauthenticateResponse').innerHTML = "Could not deauthenticate user. Check logs for more information.";
                }
            })
    }

    function setLocalApiUrl(page, https, localIpAddress, localPort) {
        var localApiUrl = (https ? "https://" : "http://") + localIpAddress + ":" + localPort;
        PluginConfig.localApiUrl = localApiUrl;
        page.querySelector('#localApiUrl').innerHTML = "Local (server) URL: <b>" + localApiUrl + "</b>";
    }

    function setCallbackRedirectUrlInputDescription(localIpAddress, localPort) {
        page.querySelector("#callbackRedirectUrlDescription").innerHTML = "Redirect the user to this URL on successful authentication.<br></br>Variables: \"{{LocalIpAddress}}\" will be converted to the detected local IP address (" + localIpAddress + "), \"{{LocalPort}}\" will be converted to the detected Jellyfin port (" + localPort + ")."
    }

    function setUserAddress(page) {
        page.querySelector('#userAddress').innerHTML = "User URL: <b>" + ApiClient.serverAddress() + "</b>";
    }

    function loadUserConfiguration(userId) {
        ApiClient.getPluginConfiguration(PluginConfig.pluginUniqueId).then(function (config) {
            let currentUser;
            if (config.UserConfig != null && config.UserConfig.length > 0) {
                currentUser = config.UserConfig.filter(function (item) {
                    return item.UserId === userId;
                })[0];
            } else {
                currentUser = null;
            }

            if (!currentUser) {
                // user does not have an existing configuration setup so use default values.
                currentUser = {};
                currentUser.LibraryToCheck = [];
                currentUser.PlanToWatchOnly = true;
                currentUser.RewatchCompleted = true;
            }

            PluginConfig.LibraryToCheck = currentUser.LibraryToCheck || [];
            document.querySelector('#PlanToWatchOnly').checked = currentUser.PlanToWatchOnly;
            document.querySelector('#RewatchCompleted').checked = currentUser.RewatchCompleted;
            document.querySelector('#OnlyTaggedSeries').checked = currentUser.OnlyTaggedSeries || false;
            Dashboard.hideLoadingMsg();

            ApiClient.getVirtualFolders(PluginConfig.pluginUniqueId).then(function (result) {
                var html = '';
                html += '<div data-role="controlgroup">';
                for (var x = 0; x < result.length; x++) {
                    html += '<label><input ';
                    if (PluginConfig.LibraryToCheck.includes(result[x].ItemId)) {
                        html += 'checked="true" ';
                    }
                    html += 'is="emby-checkbox" class="library" type="checkbox" data-mini="true" id="' + result[x].ItemId + '" name="' + result[x].Name + '"/><span>' + result[x].Name + '</span></label>';
                }
                html += '</div>';
                document.querySelector('#libraries').innerHTML = html;
            });
        });
    }

    function loadProviderConfiguration(page) {
        const providerName = page.querySelector('#selectProvider').value;
        Dashboard.showLoadingMsg();
        ApiClient.getPluginConfiguration(PluginConfig.pluginUniqueId).then(function (config) {
            let provider;
            if (config.ProviderApiAuth != null && config.ProviderApiAuth.length > 0) {
                provider = config.ProviderApiAuth.filter(function (item) {
                    return item.Name === providerName;
                })[0];
            } else {
                provider = null;
            }

            if (!provider) {
                provider = {};
                provider.Name = providerName;
                provider.ClientId = "";
                provider.ClientSecret = "";
            }

            page.querySelector('#clientId').value = provider.ClientId;
            page.querySelector('#clientSecret').value = provider.ClientSecret;
            if (config.animeListSaveLocation)
                page.querySelector('#animeListSaveLocation').value = config.animeListSaveLocation;
            if (config.enableUserPages)
                page.querySelector('#enableUserPages').checked = config.enableUserPages;
            if (config.watchedTickboxUpdatesProvider)
                page.querySelector('#watchedTickboxUpdatesProvider').checked = config.watchedTickboxUpdatesProvider;
            if (config.callbackRedirectUrl)
                page.querySelector('#callbackRedirectUrlInput').value = config.callbackRedirectUrl;
            if (config.shikimoriAppName)
                page.querySelector('#shikimoriAppName').value = config.shikimoriAppName;
            if (config.shikimoriDomain)
                page.querySelector('#shikimoriDomain').value = config.shikimoriDomain;
            if (config.simklUpdateAll)
                page.querySelector('#simklUpdateAll').checked = config.simklUpdateAll;
            if (config.updateNsfw)
                page.querySelector('#UpdateNsfw').checked = config.updateNsfw;
            page.querySelector('#anilistKeepFinalEpisodeWatching').checked = config.anilistKeepFinalEpisodeWatching !== false;
            page.querySelector('#linkTimeExpire').value = config.authenticationLinkExpireTimeMinutes && config.authenticationLinkExpireTimeMinutes !== 0 ? config.authenticationLinkExpireTimeMinutes : 1440;

            page.querySelector('#clientSecretLabel').style.display = "block";
            page.querySelector('#clientSecret').style.display = "block";
            page.querySelector('#clientSecretDescription').style.display = "block";
            page.querySelector('#authorizeDevice').style.display = "block";
            page.querySelector('#authorizeDeviceDescription').style.display = "block";
            page.querySelector('#shikimoriDetails').style.display = "none";
            page.querySelector('#simklUpdateAllContainer').style.display = "none";
            page.querySelector('#testAuthenticationDescription').innerHTML = "Once you have authenticated your user, click the below button to test the authentication:";
            page.querySelector('#clientIdLabel').innerHTML = "Client ID";
            page.querySelector('#clientIdDescription').innerHTML = "The client ID from your provider application.";
            page.querySelector('#clientSecretLabel').innerHTML = "Client Secret";
            page.querySelector('#clientSecretDescription').innerHTML = "The client secret from your provider application.<b>This value will be stored in plain text in the plugin config. Make sure no untrusted users have access to the file.</b>";
            if (providerName === "Kitsu") {
                page.querySelector('#clientIdLabel').innerHTML = "Username";
                page.querySelector('#clientIdDescription').innerHTML = "The username used to login to the provider application.";
                page.querySelector('#clientSecretLabel').innerHTML = "Password";
                page.querySelector('#clientSecretDescription').innerHTML = "The password used to login to the provider application.<b>This value will be stored in plain text in the plugin config. Make sure no untrusted users have access to the file.</b>";
            } else if (providerName === "Annict") {
                page.querySelector('#clientIdLabel').innerHTML = "Personal Access Token";
                page.querySelector('#clientIdDescription').innerHTML = "The personal access token from your provider application.<b>This value will be stored in plain text in the plugin config. Make sure no untrusted users have access to the file.</b>"
                page.querySelector('#clientSecret').style.display = "none";
                page.querySelector('#clientSecretLabel').style.display = "none";
                page.querySelector('#clientSecretDescription').style.display = "none";
                page.querySelector('#authorizeDevice').style.display = "none";
                page.querySelector('#authorizeDeviceDescription').style.display = "none";
                page.querySelector('#testAuthenticationDescription').innerHTML = "Click the below button to test the authentication:";
            } else if (providerName === "Shikimori") {
                page.querySelector('#shikimoriDetails').style.display = "block";
            } else if (providerName === "Simkl") {
                page.querySelector('#simklUpdateAllContainer').style.display = "block";
            }

            if (config.callbackUrl)
                page.querySelector('#apiUrl').value = config.callbackUrl;
            if (config.armServerBaseUrl)
                page.querySelector('#armServerBaseUrlInput').value = config.armServerBaseUrl;
            Dashboard.hideLoadingMsg();
        });
    }

    function setProviderApiAuthConfig(config) {
        const name = document.querySelector('#selectProvider').value;
        const clientId = document.querySelector('#clientId').value;
        const clientSecret = document.querySelector('#clientSecret').value;
        const apiUrl = document.querySelector('#apiUrl').value;
        if (config.ProviderApiAuth != null && config.ProviderApiAuth.length > 0) {
            let authConfig = config.ProviderApiAuth.filter(function (item) {
                return item.Name === name
            })[0];

            if (!authConfig && clientId && clientSecret) {
                authConfig = {
                    Name: name,
                    ClientId: clientId,
                    ClientSecret: clientSecret
                };

                config.ProviderApiAuth.push(authConfig);
            } else if (clientId && clientSecret && name !== "Kitsu") {
                authConfig.ClientId = clientId;
                authConfig.ClientSecret = clientSecret;
            } else if (authConfig) {
                const idx = config.ProviderApiAuth.indexOf(authConfig);
                if (idx !== -1) {
                    config.ProviderApiAuth.splice(idx, 1);
                }
            }
        } else {
            config.ProviderApiAuth = [];
            config.ProviderApiAuth.push({
                Name: name,
                ClientId: document.querySelector('#clientId').value,
                ClientSecret: document.querySelector('#clientSecret').value
            });
        }

        if (apiUrl) {
            config.callbackUrl = apiUrl;
        } else {
            delete config.callbackUrl;
        }
    }

    function saveUserConfig(common, quiet) {
        return ApiClient.getPluginConfiguration(PluginConfig.pluginUniqueId).then(function (config) {
            var userId = page.querySelector('#selectUser').value;

            let userConfig;
            if (config.UserConfig != null && config.UserConfig.length > 0) {
                userConfig = config.UserConfig.filter(function (item) {
                    return item.UserId == userId;
                })[0];
            } else {
                config.UserConfig = [];
                userConfig = null;
            }

            if (!userConfig) {
                userConfig = {};
                config.UserConfig.push(userConfig);
            }
            setProviderApiAuthConfig(config);
            config.animeListSaveLocation = page.querySelector('#animeListSaveLocation').value;
            config.enableUserPages = page.querySelector('#enableUserPages').checked;
            config.watchedTickboxUpdatesProvider = page.querySelector('#watchedTickboxUpdatesProvider').checked;
            config.callbackRedirectUrl = page.querySelector('#callbackRedirectUrlInput').value;
            config.shikimoriAppName = page.querySelector('#shikimoriAppName').value;
            config.shikimoriDomain = page.querySelector('#shikimoriDomain').value;
            config.simklUpdateAll = page.querySelector('#simklUpdateAll').checked;
            config.updateNsfw = page.querySelector('#UpdateNsfw').checked;
            config.anilistKeepFinalEpisodeWatching = page.querySelector('#anilistKeepFinalEpisodeWatching').checked;
            config.authenticationLinkExpireTimeMinutes = page.querySelector('#linkTimeExpire').value;
            config.armServerBaseUrl = page.querySelector('#armServerBaseUrlInput').value;

            userConfig.LibraryToCheck = Array.prototype.map.call(page.querySelectorAll('.library:checked'), element => {
                return element.getAttribute('id');
            });
            userConfig.UserId = userId;
            userConfig.PlanToWatchOnly = page.querySelector('#PlanToWatchOnly').checked;
            userConfig.RewatchCompleted = page.querySelector('#RewatchCompleted').checked;
            userConfig.OnlyTaggedSeries = page.querySelector('#OnlyTaggedSeries').checked;

            if (page.querySelector('#selectProvider').value === "Annict") {
                // just save the details directly
                if (!userConfig.UserApiAuth)
                    userConfig.UserApiAuth = [];
                var existingConfig = userConfig.UserApiAuth.filter(i => i.Name === "Annict");
                if (existingConfig.length > 0) {
                    existingConfig[0].AccessToken = page.querySelector('#clientId').value.toString();
                } else {
                    userConfig.UserApiAuth.push({
                        "Name": "Annict",
                        "AccessToken": page.querySelector('#clientId').value.toString()
                    })
                }
            }

            return ApiClient.updatePluginConfiguration(PluginConfig.pluginUniqueId, config).then(function (result) {
                if (!quiet) {
                    Dashboard.processPluginConfigurationUpdateResult(result);
                }
                return ApiClient.getUsers()
                    .then(function (users) {
                        common.populateUserList(page, users, '#selectUser');
                        page.querySelector('#selectUser').value = userId;
                        loadUserConfiguration(userId);
                    })
                    .catch(error => console.log("Could not populate users list: " + error));
            });
        });
    }

    async function initEpisodeOverrides(page, routeParams) {
        const PROVIDERS = [
            { key: 'anilist', label: 'AniList', field: 'AniListId', numeric: true },
            { key: 'mal', label: 'MAL', field: 'MalId', numeric: true },
            { key: 'kitsu', label: 'Kitsu', field: 'KitsuId', numeric: true },
            { key: 'annict', label: 'Annict', field: 'AnnictId', numeric: false },
            { key: 'shikimori', label: 'Shikimori', field: 'ShikimoriId', numeric: false },
            { key: 'simkl', label: 'Simkl', field: 'SimklId', numeric: true }
        ];

        let episodeOverrides = [];
        let editingIndex = -1;
        let filterSeriesId = '';
        let filterSeriesName = '';

        const elList = page.querySelector('#overrideRulesList');
        const elOverlapBanner = page.querySelector('#overrideOverlapWarningBanner');
        const elSearchFilter = page.querySelector('#overrideSearchFilter');
        const elFilterBar = page.querySelector('#overrideSeriesFilterBar');
        const elFilterLabel = page.querySelector('#overrideSeriesFilterLabel');
        const elClearFilterBtn = page.querySelector('#clearOverrideSeriesFilter');

        const elFormTitle = page.querySelector('#overrideFormTitle');
        const elEnabled = page.querySelector('#overrideEnabled');
        const elLabel = page.querySelector('#overrideLabel');
        const elSeriesSelect = page.querySelector('#overrideSeriesSelect');
        const elSeriesName = page.querySelector('#overrideSeriesName');
        const elSeriesId = page.querySelector('#overrideSeriesId');
        const elSeason = page.querySelector('#overrideJellyfinSeason');
        const elFromEp = page.querySelector('#overrideFromEpisode');
        const elToEp = page.querySelector('#overrideToEpisode');
        const elTargetStart = page.querySelector('#overrideTargetStartEpisode');
        const elPreview = page.querySelector('#overrideMappingPreview');
        const elFormOverlap = page.querySelector('#overrideFormOverlapWarning');
        const elFormError = page.querySelector('#overrideFormError');
        const elSaveStatus = page.querySelector('#overrideSaveStatus');
        const elSaveBtn = page.querySelector('#saveOverrideRuleBtn');
        const elCancelBtn = page.querySelector('#cancelOverrideEditBtn');
        const providerCheckboxes = Array.from(page.querySelectorAll('.override-provider-cb'));

        function getQueryParam(key) {
            if (routeParams && routeParams[key]) {
                return String(routeParams[key]);
            }
            const sources = [window.location.search || '', (window.location.hash || '').split('?')[1] || ''];
            for (const src of sources) {
                if (!src) continue;
                const sp = new URLSearchParams(src);
                const val = sp.get(key);
                if (val) return val;
            }
            return '';
        }

        function escapeHtml(str) {
            return String(str ?? '')
                .replace(/&/g, '&amp;')
                .replace(/</g, '&lt;')
                .replace(/>/g, '&gt;')
                .replace(/"/g, '&quot;');
        }

        function normalizeGuid(val) {
            return String(val || '').trim().replace(/-/g, '').toLowerCase();
        }

        function normalizeProvider(val) {
            const p = String(val || '').trim().toLowerCase();
            return p === 'myanimelist' ? 'mal' : p;
        }

        function rulesShareSeries(a, b) {
            const aId = normalizeGuid(a.SeriesId);
            const bId = normalizeGuid(b.SeriesId);
            if (aId && bId) {
                return aId === bId;
            }
            const aName = String(a.SeriesName || '').trim().toLowerCase();
            const bName = String(b.SeriesName || '').trim().toLowerCase();
            return Boolean(aName && bName && aName === bName);
        }

        function rangesOverlap(a, b) {
            const aFrom = Number(a.FromEpisode) || 0;
            const bFrom = Number(b.FromEpisode) || 0;
            const aTo = a.ToEpisode === null || a.ToEpisode === undefined || a.ToEpisode === '' ? Number.POSITIVE_INFINITY : Number(a.ToEpisode);
            const bTo = b.ToEpisode === null || b.ToEpisode === undefined || b.ToEpisode === '' ? Number.POSITIVE_INFINITY : Number(b.ToEpisode);
            return aFrom <= bTo && bFrom <= aTo;
        }

        function sharedProviders(a, b) {
            const setA = new Set((a.Providers || []).map(normalizeProvider));
            const shared = [];
            for (const p of (b.Providers || [])) {
                const np = normalizeProvider(p);
                if (setA.has(np) && !shared.includes(np)) {
                    shared.push(np);
                }
            }
            return shared;
        }

        function findOverlapsForRule(candidate, ignoreIdx) {
            const conflicts = [];
            if (!candidate || !candidate.Enabled) return conflicts;
            for (let i = 0; i < episodeOverrides.length; i++) {
                if (i === ignoreIdx) continue;
                const other = episodeOverrides[i];
                if (!other || !other.Enabled) continue;
                if (Number(candidate.JellyfinSeason) !== Number(other.JellyfinSeason)) continue;
                if (!rulesShareSeries(candidate, other)) continue;
                if (!rangesOverlap(candidate, other)) continue;
                const shared = sharedProviders(candidate, other);
                if (shared.length > 0) {
                    conflicts.push({ index: i, rule: other, providers: shared });
                }
            }
            return conflicts;
        }

        function getAllOverlaps() {
            const pairs = [];
            for (let i = 0; i < episodeOverrides.length; i++) {
                const a = episodeOverrides[i];
                if (!a || !a.Enabled) continue;
                for (let j = i + 1; j < episodeOverrides.length; j++) {
                    const b = episodeOverrides[j];
                    if (!b || !b.Enabled) continue;
                    if (Number(a.JellyfinSeason) !== Number(b.JellyfinSeason)) continue;
                    if (!rulesShareSeries(a, b)) continue;
                    if (!rangesOverlap(a, b)) continue;
                    const shared = sharedProviders(a, b);
                    if (shared.length > 0) {
                        pairs.push({ firstIndex: i, secondIndex: j, shared });
                    }
                }
            }
            return pairs;
        }

        function readFormRule() {
            const selectedProviders = [];
            const idValues = {};
            for (const p of PROVIDERS) {
                const cb = page.querySelector(`.override-provider-cb[data-provider="${p.key}"]`);
                const input = page.querySelector(`#overrideId_${p.key}`);
                const val = input ? input.value.trim() : '';
                idValues[p.field] = val;
                if (cb && cb.checked) {
                    selectedProviders.push(p.key);
                }
            }

            const toRaw = elToEp.value.trim();
            return {
                Enabled: elEnabled.checked,
                Label: elLabel.value.trim(),
                SeriesName: elSeriesName.value.trim(),
                SeriesId: elSeriesId.value.trim(),
                JellyfinSeason: parseInt(elSeason.value, 10),
                FromEpisode: parseInt(elFromEp.value, 10),
                ToEpisode: toRaw === '' ? null : parseInt(toRaw, 10),
                TargetStartEpisode: parseInt(elTargetStart.value, 10),
                Providers: selectedProviders,
                AniListId: idValues.AniListId,
                MalId: idValues.MalId,
                KitsuId: idValues.KitsuId,
                AnnictId: idValues.AnnictId,
                ShikimoriId: idValues.ShikimoriId,
                SimklId: idValues.SimklId
            };
        }

        function validateRule(rule) {
            if (!rule.SeriesId && !rule.SeriesName) {
                return 'Please enter a Series Name or Series ID.';
            }
            if (!Number.isInteger(rule.JellyfinSeason) || rule.JellyfinSeason < 0) {
                return 'Jellyfin Season must be 0 or greater.';
            }
            if (!Number.isInteger(rule.FromEpisode) || rule.FromEpisode < 1) {
                return 'From Ep must be at least 1.';
            }
            if (rule.ToEpisode !== null && (!Number.isInteger(rule.ToEpisode) || rule.ToEpisode < rule.FromEpisode)) {
                return 'To Ep must be blank (∞) or greater than or equal to From Ep.';
            }
            if (!Number.isInteger(rule.TargetStartEpisode) || rule.TargetStartEpisode < 1) {
                return 'Counts as Ep # must be at least 1.';
            }
            if (!rule.Providers || rule.Providers.length === 0) {
                return 'Select at least one provider in Applies To.';
            }
            for (const pKey of rule.Providers) {
                const meta = PROVIDERS.find(p => p.key === pKey);
                if (!meta) continue;
                const val = (rule[meta.field] || '').trim();
                if (!val) {
                    return `${meta.label} is selected — please enter its target ID.`;
                }
                if (meta.numeric && (!/^\d+$/.test(val) || parseInt(val, 10) <= 0)) {
                    return `${meta.label} ID must be a positive number.`;
                }
            }
            return null;
        }

        function updateFormPreview() {
            const rule = readFormRule();
            const seasonNum = Number.isInteger(rule.JellyfinSeason) && rule.JellyfinSeason >= 0 ? rule.JellyfinSeason : 1;
            const fromEp = Number.isInteger(rule.FromEpisode) && rule.FromEpisode >= 1 ? rule.FromEpisode : 1;
            const startEp = Number.isInteger(rule.TargetStartEpisode) && rule.TargetStartEpisode >= 1 ? rule.TargetStartEpisode : 1;
            const toEp = rule.ToEpisode !== null && Number.isInteger(rule.ToEpisode) ? rule.ToEpisode : null;

            const sPad = String(seasonNum).padStart(2, '0');
            const sample1 = `S${sPad}E${String(fromEp).padStart(2, '0')} → Ep ${startEp}`;
            const sample2 = `S${sPad}E${String(fromEp + 1).padStart(2, '0')} → Ep ${startEp + 1}`;
            let rangeTail = '(open-ended ∞)';
            if (toEp !== null && toEp >= fromEp) {
                const endTarget = toEp - fromEp + startEp;
                rangeTail = `… S${sPad}E${String(toEp).padStart(2, '0')} → Ep ${endTarget}`;
            }

            const targets = rule.Providers
                .map(pk => {
                    const meta = PROVIDERS.find(p => p.key === pk);
                    const id = meta ? rule[meta.field] : '';
                    return meta ? `${meta.label}: ${id || '?'}` : pk;
                })
                .join(' | ');

            elPreview.textContent = `Preview: ${sample1} | ${sample2} ${rangeTail}` + (targets ? `  [${targets}]` : '  [No providers selected]');

            const conflicts = validateRule(rule) === null ? findOverlapsForRule(rule, editingIndex) : [];
            if (conflicts.length > 0) {
                const desc = conflicts.map(c => `#${c.index + 1} (${c.rule.Label || c.rule.SeriesName}, ${c.providers.join('/')})`).join(', ');
                elFormOverlap.style.display = 'block';
                elFormOverlap.textContent = `Overlap warning: overlaps enabled rule(s) ${desc}. First enabled rule top-to-bottom will win.`;
            } else {
                elFormOverlap.style.display = 'none';
                elFormOverlap.textContent = '';
            }
        }

        function syncProviderInputs() {
            for (const cb of providerCheckboxes) {
                const key = cb.getAttribute('data-provider');
                const input = page.querySelector(`#overrideId_${key}`);
                if (input) {
                    input.disabled = !cb.checked;
                }
            }
            updateFormPreview();
        }

        function resetForm() {
            editingIndex = -1;
            elFormTitle.textContent = 'Add Override Rule';
            elSaveBtn.querySelector('span').textContent = 'Add Rule';
            elCancelBtn.style.display = 'none';
            elEnabled.checked = true;
            elLabel.value = '';
            elSeriesName.value = filterSeriesName || '';
            elSeriesId.value = filterSeriesId || '';
            elSeason.value = '1';
            elFromEp.value = '1';
            elToEp.value = '';
            elTargetStart.value = '1';
            for (const p of PROVIDERS) {
                const cb = page.querySelector(`.override-provider-cb[data-provider="${p.key}"]`);
                const input = page.querySelector(`#overrideId_${p.key}`);
                if (cb) cb.checked = false;
                if (input) input.value = '';
            }
            elFormError.style.display = 'none';
            syncProviderInputs();
        }

        function startEdit(index) {
            const rule = episodeOverrides[index];
            if (!rule) return;
            editingIndex = index;
            elFormTitle.textContent = `Edit Override Rule #${index + 1}`;
            elSaveBtn.querySelector('span').textContent = 'Update Rule';
            elCancelBtn.style.display = 'inline-flex';
            elEnabled.checked = rule.Enabled !== false;
            elLabel.value = rule.Label || '';
            elSeriesName.value = rule.SeriesName || '';
            elSeriesId.value = rule.SeriesId || '';
            elSeason.value = String(rule.JellyfinSeason ?? 1);
            elFromEp.value = String(rule.FromEpisode ?? 1);
            elToEp.value = rule.ToEpisode !== null && rule.ToEpisode !== undefined ? String(rule.ToEpisode) : '';
            elTargetStart.value = String(rule.TargetStartEpisode ?? 1);

            const activeSet = new Set((rule.Providers || []).map(normalizeProvider));
            for (const p of PROVIDERS) {
                const cb = page.querySelector(`.override-provider-cb[data-provider="${p.key}"]`);
                const input = page.querySelector(`#overrideId_${p.key}`);
                if (cb) cb.checked = activeSet.has(p.key);
                if (input) input.value = rule[p.field] || '';
            }

            elFormError.style.display = 'none';
            syncProviderInputs();
            elFormTitle.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }

        function showStatus(msg) {
            elSaveStatus.textContent = msg;
            elSaveStatus.style.display = 'block';
            setTimeout(() => {
                if (elSaveStatus.textContent === msg) {
                    elSaveStatus.style.display = 'none';
                }
            }, 3500);
        }

        async function persistEpisodeOverrides(statusMessage) {
            const freshConfig = await ApiClient.getPluginConfiguration(PluginConfig.pluginUniqueId);
            freshConfig.EpisodeOverrides = episodeOverrides;
            await ApiClient.updatePluginConfiguration(PluginConfig.pluginUniqueId, freshConfig);
            showStatus(statusMessage || 'Episode overrides saved.');
        }

        function matchesActiveFilters(rule) {
            if (filterSeriesId || filterSeriesName) {
                const rId = normalizeGuid(rule.SeriesId);
                const fId = normalizeGuid(filterSeriesId);
                const idMatch = fId && rId && fId === rId;
                const nameMatch = filterSeriesName && String(rule.SeriesName || '').trim().toLowerCase() === filterSeriesName.trim().toLowerCase();
                if (!idMatch && !nameMatch) return false;
            }
            const q = (elSearchFilter.value || '').trim().toLowerCase();
            if (!q) return true;
            return [rule.SeriesName, rule.SeriesId, rule.Label]
                .some(v => String(v || '').toLowerCase().includes(q));
        }

        function renderRules() {
            const overlaps = getAllOverlaps();
            const overlappingIndices = new Set();
            for (const pair of overlaps) {
                overlappingIndices.add(pair.firstIndex);
                overlappingIndices.add(pair.secondIndex);
            }

            if (overlaps.length > 0) {
                elOverlapBanner.style.display = 'block';
                elOverlapBanner.textContent = `Overlap detected on ${overlaps.length} rule pair(s). Topmost enabled rule takes priority when playing an overlapping episode.`;
            } else {
                elOverlapBanner.style.display = 'none';
            }

            const visibleEntries = [];
            for (let i = 0; i < episodeOverrides.length; i++) {
                if (matchesActiveFilters(episodeOverrides[i])) {
                    visibleEntries.push({ index: i, rule: episodeOverrides[i] });
                }
            }

            if (visibleEntries.length === 0) {
                elList.innerHTML = `<div style="padding: 1em; opacity: 0.75;">${episodeOverrides.length === 0 ? 'No episode override rules configured yet.' : 'No rules match the current filter.'}</div>`;
                return;
            }

            elList.innerHTML = visibleEntries.map(({ index, rule }) => {
                const rangeText = `${rule.FromEpisode}–${rule.ToEpisode !== null && rule.ToEpisode !== undefined ? rule.ToEpisode : '∞'}`;
                const titleText = rule.Label ? `${escapeHtml(rule.Label)}` : `${escapeHtml(rule.SeriesName || rule.SeriesId)}`;
                const subText = `${escapeHtml(rule.SeriesName || '(No name)')}${rule.SeriesId ? ` • GUID: ${escapeHtml(rule.SeriesId)}` : ''}`;
                const providerBadges = (rule.Providers || []).map(pk => {
                    const meta = PROVIDERS.find(p => p.key === normalizeProvider(pk));
                    if (!meta) return '';
                    const id = rule[meta.field] || '';
                    return `<span style="display: inline-block; padding: 0.15em 0.5em; margin-right: 0.35em; margin-top: 0.25em; border-radius: 4px; background: rgba(0, 164, 220, 0.2); font-size: 0.85em;">${meta.label}: ${escapeHtml(id)}</span>`;
                }).join('');
                const overlapBadge = overlappingIndices.has(index)
                    ? `<span style="display: inline-block; padding: 0.15em 0.5em; margin-left: 0.4em; border-radius: 4px; background: rgba(255, 167, 38, 0.25); color: #ffd180; font-size: 0.8em;">Overlaps</span>`
                    : '';

                return `
                <div class="listItem listItem-border" data-rule-index="${index}" style="display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75em; padding: 0.75em; ${rule.Enabled === false ? 'opacity: 0.55;' : ''}">
                    <div style="flex: 1 1 300px;">
                        <div style="display: flex; align-items: center; gap: 0.5em; flex-wrap: wrap;">
                            <strong>#${index + 1} ${titleText}</strong>
                            ${overlapBadge}
                            <span style="opacity: 0.8; font-size: 0.9em;">S${String(rule.JellyfinSeason).padStart(2, '0')} • Ep ${escapeHtml(rangeText)} → starts Ep ${rule.TargetStartEpisode}</span>
                        </div>
                        <div style="font-size: 0.85em; opacity: 0.75; margin-top: 0.2em;">${subText}</div>
                        <div style="margin-top: 0.25em;">${providerBadges}</div>
                    </div>
                    <div style="display: flex; align-items: center; gap: 0.4em; flex-wrap: wrap;">
                        <label class="emby-checkbox-label" style="margin: 0 0.4em 0 0;">
                            <input type="checkbox" is="emby-checkbox" class="override-toggle-cb" data-index="${index}" ${rule.Enabled !== false ? 'checked' : ''} />
                            <span>Enabled</span>
                        </label>
                        <button is="emby-button" type="button" class="raised emby-button override-up-btn" data-index="${index}" ${index === 0 ? 'disabled' : ''} title="Move Up" style="margin:0; min-width: 2.2em; padding: 0.35em 0.6em;">▲</button>
                        <button is="emby-button" type="button" class="raised emby-button override-down-btn" data-index="${index}" ${index === episodeOverrides.length - 1 ? 'disabled' : ''} title="Move Down" style="margin:0; min-width: 2.2em; padding: 0.35em 0.6em;">▼</button>
                        <button is="emby-button" type="button" class="raised emby-button override-edit-btn" data-index="${index}" style="margin:0; padding: 0.35em 0.75em;">Edit</button>
                        <button is="emby-button" type="button" class="raised emby-button override-del-btn" data-index="${index}" style="margin:0; padding: 0.35em 0.75em;">Delete</button>
                    </div>
                </div>`;
            }).join('');

            elList.querySelectorAll('.override-toggle-cb').forEach(cb => {
                cb.addEventListener('change', async () => {
                    const idx = parseInt(cb.getAttribute('data-index'), 10);
                    episodeOverrides[idx].Enabled = cb.checked;
                    renderRules();
                    await persistEpisodeOverrides('Rule status updated.');
                });
            });

            elList.querySelectorAll('.override-up-btn').forEach(btn => {
                btn.addEventListener('click', async () => {
                    const idx = parseInt(btn.getAttribute('data-index'), 10);
                    if (idx > 0) {
                        const tmp = episodeOverrides[idx - 1];
                        episodeOverrides[idx - 1] = episodeOverrides[idx];
                        episodeOverrides[idx] = tmp;
                        renderRules();
                        await persistEpisodeOverrides('Rule priority moved up.');
                    }
                });
            });

            elList.querySelectorAll('.override-down-btn').forEach(btn => {
                btn.addEventListener('click', async () => {
                    const idx = parseInt(btn.getAttribute('data-index'), 10);
                    if (idx < episodeOverrides.length - 1) {
                        const tmp = episodeOverrides[idx + 1];
                        episodeOverrides[idx + 1] = episodeOverrides[idx];
                        episodeOverrides[idx] = tmp;
                        renderRules();
                        await persistEpisodeOverrides('Rule priority moved down.');
                    }
                });
            });

            elList.querySelectorAll('.override-edit-btn').forEach(btn => {
                btn.addEventListener('click', () => {
                    const idx = parseInt(btn.getAttribute('data-index'), 10);
                    startEdit(idx);
                });
            });

            elList.querySelectorAll('.override-del-btn').forEach(btn => {
                btn.addEventListener('click', async () => {
                    const idx = parseInt(btn.getAttribute('data-index'), 10);
                    episodeOverrides.splice(idx, 1);
                    if (editingIndex === idx) {
                        resetForm();
                    } else if (editingIndex > idx) {
                        editingIndex--;
                    }
                    renderRules();
                    await persistEpisodeOverrides('Rule deleted.');
                });
            });
        }

        async function populateSeriesPicker() {
            try {
                const uid = ApiClient.getCurrentUserId();
                const res = await ApiClient.getItems(uid, {
                    IncludeItemTypes: 'Series',
                    Recursive: true,
                    SortBy: 'SortName',
                    SortOrder: 'Ascending'
                });
                const items = (res && res.Items) ? res.Items : [];
                let html = '<option value="">-- Select a series (or type manually) --</option>';
                for (const item of items) {
                    html += `<option value="${escapeHtml(item.Id)}" data-name="${escapeHtml(item.Name)}">${escapeHtml(item.Name)}</option>`;
                }
                elSeriesSelect.innerHTML = html;
            } catch (err) {
                console.log('Could not load series list for override picker: ' + err);
            }
        }

        elSeriesSelect.addEventListener('change', () => {
            const opt = elSeriesSelect.options[elSeriesSelect.selectedIndex];
            if (opt && opt.value) {
                elSeriesId.value = opt.value;
                elSeriesName.value = opt.getAttribute('data-name') || opt.textContent;
                updateFormPreview();
            }
        });

        for (const cb of providerCheckboxes) {
            cb.addEventListener('change', syncProviderInputs);
        }
        for (const p of PROVIDERS) {
            const input = page.querySelector(`#overrideId_${p.key}`);
            if (input) input.addEventListener('input', updateFormPreview);
        }
        [elLabel, elSeriesName, elSeriesId, elSeason, elFromEp, elToEp, elTargetStart, elEnabled].forEach(el => {
            el.addEventListener('input', updateFormPreview);
            el.addEventListener('change', updateFormPreview);
        });

        elSearchFilter.addEventListener('input', renderRules);
        elClearFilterBtn.addEventListener('click', () => {
            filterSeriesId = '';
            filterSeriesName = '';
            elFilterBar.style.display = 'none';
            renderRules();
        });

        elCancelBtn.addEventListener('click', resetForm);

        elSaveBtn.addEventListener('click', async () => {
            elFormError.style.display = 'none';
            const rule = readFormRule();
            const validationError = validateRule(rule);
            if (validationError) {
                elFormError.textContent = validationError;
                elFormError.style.display = 'block';
                return;
            }

            if (editingIndex >= 0 && editingIndex < episodeOverrides.length) {
                episodeOverrides[editingIndex] = rule;
                resetForm();
                renderRules();
                await persistEpisodeOverrides('Override rule updated.');
            } else {
                episodeOverrides.push(rule);
                resetForm();
                renderRules();
                await persistEpisodeOverrides('Override rule added.');
            }
        });

        filterSeriesId = getQueryParam('seriesId');
        filterSeriesName = getQueryParam('seriesName');
        if (filterSeriesId || filterSeriesName) {
            elFilterBar.style.display = 'flex';
            elFilterLabel.textContent = `Filtered for series: ${filterSeriesName || filterSeriesId}`;
        }

        const cfg = await ApiClient.getPluginConfiguration(PluginConfig.pluginUniqueId);
        episodeOverrides = Array.isArray(cfg.EpisodeOverrides) ? cfg.EpisodeOverrides : [];
        resetForm();
        renderRules();
        populateSeriesPicker();

        if (filterSeriesId || filterSeriesName) {
            const section = page.querySelector('#episodeOverridesSection');
            if (section) {
                setTimeout(() => section.scrollIntoView({ behavior: 'smooth', block: 'start' }), 150);
            }
        }
    }
}
