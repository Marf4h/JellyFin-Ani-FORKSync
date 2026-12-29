// Modified by Marf4h (JellyFin-Ani-FORKSync) on 2026-12-29 (GPL-3.0-only)
using System.Collections.Generic;
using jellyfin_ani_sync.Models;
using MediaBrowser.Model.Plugins;

namespace jellyfin_ani_sync.Configuration {
    /// <summary>
    /// Manual episode range override rule.
    /// </summary>
    public class EpisodeRangeOverride {
        public bool Enabled { get; set; } = true;
        public string SeriesId { get; set; } = string.Empty;
        public string SeriesName { get; set; } = string.Empty;
        public int JellyfinSeason { get; set; } = 1;
        public int FromEpisode { get; set; }
        public int? ToEpisode { get; set; }
        public int TargetStartEpisode { get; set; } = 1;
        public List<string> Providers { get; set; } = new();
        public string AniListId { get; set; } = string.Empty;
        public string MalId { get; set; } = string.Empty;
        public string KitsuId { get; set; } = string.Empty;
        public string AnnictId { get; set; } = string.Empty;
        public string ShikimoriId { get; set; } = string.Empty;
        public string SimklId { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
    }

    /// <summary>
    /// Plugin configuration.
    /// </summary>
    public class PluginConfiguration : BasePluginConfiguration {

        /// <summary>
        /// Custom user configuration details.
        /// </summary>
        public UserConfig[] UserConfig { get; set; }

        /// <summary>
        /// Authentication details of the anime API providers.
        /// </summary>
        public ProviderApiAuth[] ProviderApiAuth { get; set; }

        /// <summary>
        /// Overriden callback URL set if the user is using Jellyfin over the internet. Generally should not be set if the user is on LAN.
        /// </summary>
        public string callbackUrl { get; set; }
        
        /// <summary>
        /// The URL to redirect the user to on successful authentication.
        /// </summary>
        public string callbackRedirectUrl { get; set; }
        
        /// <summary>
        /// Save location of the anime list.
        /// </summary>
        public string animeListSaveLocation { get; set; }
        
        /// <summary>
        /// Whether or not marking an episode/movie as watched sends an update to the provider API.
        /// </summary>
        public bool watchedTickboxUpdatesProvider { get; set; }

        /// <summary>
        /// Keep AniList entries as watching when the final known episode is watched.
        /// </summary>
        public bool anilistKeepFinalEpisodeWatching { get; set; } = true;
        
        /// <summary>
        /// Shikimori app name, which is required on all Shikimori API calls
        /// </summary>
        public string shikimoriAppName { get; set; }
        
        /// <summary>
        /// True to update all simkl series episodes to current point.
        /// </summary>
        public bool simklUpdateAll { get; set; }
        
        /// <summary>
        /// True to update NSFW anime.
        /// </summary>
        public bool updateNsfw { get; set; }

        /// <summary>
        /// How long the memory cache holds onto users authentication details in minutes.
        /// </summary>
        public long authenticationLinkExpireTimeMinutes { get; set; }
        
        /// <summary>
        /// Custom ARM server base URL.
        /// </summary>
        public string armServerBaseUrl { get; set; }
        
        /// <summary>
        /// True to enable user authentication pages.
        /// </summary>
        public bool enableUserPages { get; set; }
        
        /// <summary>
        /// The custom domain for the Shikimori provider.
        /// </summary>
        public string shikimoriDomain { get; set; }

        /// <summary>
        /// Manual episode range overrides for series/seasons.
        /// </summary>
        public List<EpisodeRangeOverride> EpisodeOverrides { get; set; } = new();
    }
}
