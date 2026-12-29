// Modified by Marf4h (JellyFin-Ani-FORKSync) on 2026-12-29 (GPL-3.0-only)
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using jellyfin_ani_sync.Configuration;
using Microsoft.Extensions.Logging;

namespace jellyfin_ani_sync.Helpers {
    /// <summary>
    /// Result of resolving a manual episode range override.
    /// </summary>
    public sealed class ResolvedOverride {
        public string TargetId { get; init; } = string.Empty;
        public int MappedEpisode { get; init; }
        public string MatchedLabel { get; init; } = string.Empty;
    }

    /// <summary>
    /// Resolves manual episode range overrides before external metadata lookups.
    /// </summary>
    public static class OverrideResolver {
        private static readonly string[] SupportedProviders = {
            "anilist", "mal", "kitsu", "annict", "shikimori", "simkl"
        };

        /// <summary>
        /// Normalizes a provider name or enum string into canonical lowercase key.
        /// </summary>
        public static string NormalizeProvider(string? providerName) {
            if (string.IsNullOrWhiteSpace(providerName)) {
                return string.Empty;
            }

            string normalized = providerName.Trim().ToLowerInvariant();
            return normalized switch {
                "myanimelist" => "mal",
                _ => normalized
            };
        }

        /// <summary>
        /// Resolves the first matching enabled override rule for the given series, season, episode, and provider.
        /// </summary>
        public static ResolvedOverride? Resolve(
            IEnumerable<EpisodeRangeOverride>? overrides,
            string? seriesId,
            string? seriesName,
            int seasonNumber,
            int episodeNumber,
            ApiName provider,
            ILogger? logger = null) {
            return Resolve(overrides, seriesId, seriesName, seasonNumber, episodeNumber, provider.ToString(), logger);
        }

        /// <summary>
        /// Resolves the first matching enabled override rule for the given series, season, episode, and provider.
        /// </summary>
        public static ResolvedOverride? Resolve(
            IEnumerable<EpisodeRangeOverride>? overrides,
            string? seriesId,
            string? seriesName,
            int seasonNumber,
            int episodeNumber,
            string? providerName,
            ILogger? logger = null) {
            if (overrides == null) {
                return null;
            }

            string normalizedProvider = NormalizeProvider(providerName);
            if (string.IsNullOrEmpty(normalizedProvider)) {
                return null;
            }

            foreach (EpisodeRangeOverride rule in overrides) {
                if (rule == null || !rule.Enabled) {
                    continue;
                }

                if (!MatchesSeries(rule, seriesId, seriesName)) {
                    continue;
                }

                if (rule.JellyfinSeason != seasonNumber) {
                    continue;
                }

                if (episodeNumber < rule.FromEpisode) {
                    continue;
                }

                if (rule.ToEpisode.HasValue && episodeNumber > rule.ToEpisode.Value) {
                    continue;
                }

                if (rule.Providers == null || !rule.Providers.Any(p => NormalizeProvider(p) == normalizedProvider)) {
                    continue;
                }

                string targetId = GetProviderId(rule, normalizedProvider);
                if (string.IsNullOrWhiteSpace(targetId)) {
                    logger?.LogWarning(
                        "Override rule \"{Label}\" matched {SeriesName} S{Season:00}E{Episode:00} for provider {Provider}, but target ID is empty; skipping rule",
                        rule.Label, seriesName, seasonNumber, episodeNumber, normalizedProvider);
                    continue;
                }

                int mappedEpisode = episodeNumber - rule.FromEpisode + rule.TargetStartEpisode;
                if (mappedEpisode < 1) {
                    logger?.LogWarning(
                        "Override rule \"{Label}\" produced non-positive mapped episode {MappedEpisode}; skipping rule",
                        rule.Label, mappedEpisode);
                    continue;
                }

                string label = string.IsNullOrWhiteSpace(rule.Label)
                    ? $"{rule.SeriesName} S{rule.JellyfinSeason:00} E{rule.FromEpisode}-{(rule.ToEpisode.HasValue ? rule.ToEpisode.Value.ToString() : "∞")}"
                    : rule.Label.Trim();

                logger?.LogInformation(
                    "Override matched \"{Label}\" -> {Provider} {TargetId} Ep {MappedEpisode}",
                    label, FormatProviderDisplay(normalizedProvider), targetId.Trim(), mappedEpisode);

                return new ResolvedOverride {
                    TargetId = targetId.Trim(),
                    MappedEpisode = mappedEpisode,
                    MatchedLabel = label
                };
            }

            return null;
        }

        /// <summary>
        /// Gets the explicit target ID stored on the rule for the given canonical provider key.
        /// </summary>
        public static string GetProviderId(EpisodeRangeOverride rule, string normalizedProvider) {
            if (rule == null) {
                return string.Empty;
            }

            return NormalizeProvider(normalizedProvider) switch {
                "anilist" => rule.AniListId?.Trim() ?? string.Empty,
                "mal" => rule.MalId?.Trim() ?? string.Empty,
                "kitsu" => rule.KitsuId?.Trim() ?? string.Empty,
                "annict" => rule.AnnictId?.Trim() ?? string.Empty,
                "shikimori" => rule.ShikimoriId?.Trim() ?? string.Empty,
                "simkl" => rule.SimklId?.Trim() ?? string.Empty,
                _ => string.Empty
            };
        }

        /// <summary>
        /// Validates an override rule before persistence, returning any validation error message or null if valid.
        /// </summary>
        public static string? ValidateRule(EpisodeRangeOverride? rule) {
            if (rule == null) {
                return "Override rule cannot be null.";
            }

            if (string.IsNullOrWhiteSpace(rule.SeriesId) && string.IsNullOrWhiteSpace(rule.SeriesName)) {
                return "Either Series ID or Series Name is required.";
            }

            if (rule.FromEpisode < 1) {
                return "From Episode must be at least 1.";
            }

            if (rule.ToEpisode.HasValue && rule.ToEpisode.Value < rule.FromEpisode) {
                return "To Episode must be greater than or equal to From Episode.";
            }

            if (rule.TargetStartEpisode < 1) {
                return "Target Start Episode must be at least 1.";
            }

            if (rule.Providers == null || rule.Providers.Count == 0) {
                return "At least one provider must be selected.";
            }

            foreach (string rawProvider in rule.Providers) {
                string provider = NormalizeProvider(rawProvider);
                if (!SupportedProviders.Contains(provider)) {
                    return $"Unsupported provider '{rawProvider}'.";
                }

                string id = GetProviderId(rule, provider);
                if (string.IsNullOrWhiteSpace(id)) {
                    return $"Provider '{FormatProviderDisplay(provider)}' is selected but its ID is empty.";
                }

                if (provider is "anilist" or "mal" or "kitsu" or "simkl" && !int.TryParse(id, out int numericId) || (provider is "anilist" or "mal" or "kitsu" or "simkl" && int.TryParse(id, out numericId) && numericId <= 0)) {
                    return $"Provider '{FormatProviderDisplay(provider)}' requires a positive numeric ID.";
                }
            }

            return null;
        }

        private static bool MatchesSeries(EpisodeRangeOverride rule, string? seriesId, string? seriesName) {
            bool hasRuleId = TryParseNonEmptyId(rule.SeriesId, out Guid ruleGuid, out string ruleIdNormalized);
            bool hasItemId = TryParseNonEmptyId(seriesId, out Guid itemGuid, out string itemIdNormalized);

            if (hasRuleId && hasItemId) {
                if (ruleGuid != Guid.Empty && itemGuid != Guid.Empty) {
                    return ruleGuid == itemGuid;
                }

                return string.Equals(ruleIdNormalized, itemIdNormalized, StringComparison.OrdinalIgnoreCase);
            }

            if (!string.IsNullOrWhiteSpace(rule.SeriesName) && !string.IsNullOrWhiteSpace(seriesName)) {
                return string.Equals(rule.SeriesName.Trim(), seriesName.Trim(), StringComparison.OrdinalIgnoreCase);
            }

            return false;
        }

        private static bool TryParseNonEmptyId(string? value, out Guid parsedGuid, out string normalized) {
            parsedGuid = Guid.Empty;
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(value)) {
                return false;
            }

            normalized = value.Trim();
            if (Guid.TryParse(normalized, out Guid guid)) {
                if (guid == Guid.Empty) {
                    normalized = string.Empty;
                    return false;
                }

                parsedGuid = guid;
            }

            return true;
        }

        private static string FormatProviderDisplay(string normalizedProvider) => normalizedProvider switch {
            "anilist" => "AniList",
            "mal" => "MAL",
            "kitsu" => "Kitsu",
            "annict" => "Annict",
            "shikimori" => "Shikimori",
            "simkl" => "Simkl",
            _ => normalizedProvider
        };
    }
}
