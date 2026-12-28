using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Serialization;
using jellyfin_ani_sync;
using jellyfin_ani_sync.Configuration;
using jellyfin_ani_sync.Helpers;
using jellyfin_ani_sync.Interfaces;
using jellyfin_ani_sync.Models;
using jellyfin_ani_sync.Models.Mal;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;

namespace jellyfin_ani_sync_unit_tests.HelperTests;

public class OverrideResolverTests {
    [Test]
    public void Resolve_ExactRangeMatch_MapsEpisodeCorrectly() {
        var rules = new List<EpisodeRangeOverride> {
            new() {
                Enabled = true,
                SeriesName = "JUJUTSU KAISEN",
                JellyfinSeason = 1,
                FromEpisode = 48,
                ToEpisode = 59,
                TargetStartEpisode = 1,
                Providers = new List<string> { "anilist" },
                AniListId = "172463",
                Label = "Season 3"
            }
        };

        var result = OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 58, "anilist");

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.TargetId, Is.EqualTo("172463"));
        Assert.That(result.MappedEpisode, Is.EqualTo(11));
        Assert.That(result.MatchedLabel, Is.EqualTo("Season 3"));
    }

    [Test]
    public void Resolve_OpenEndedMatch_MapsFutureEpisodeCorrectly() {
        var rules = new List<EpisodeRangeOverride> {
            new() {
                Enabled = true,
                SeriesName = "JUJUTSU KAISEN",
                JellyfinSeason = 1,
                FromEpisode = 48,
                ToEpisode = null,
                TargetStartEpisode = 1,
                Providers = new List<string> { "anilist" },
                AniListId = "172463",
                Label = "Season 3: The Culling Game Pt. 1"
            }
        };

        var result = OverrideResolver.Resolve(rules, null, "jujutsu kaisen", 1, 60, "anilist");

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.TargetId, Is.EqualTo("172463"));
        Assert.That(result.MappedEpisode, Is.EqualTo(13));
    }

    [Test]
    public void Resolve_NonMatchingSeasonOrSeries_ReturnsNull() {
        var rules = new List<EpisodeRangeOverride> {
            new() {
                Enabled = true,
                SeriesName = "JUJUTSU KAISEN",
                JellyfinSeason = 1,
                FromEpisode = 48,
                ToEpisode = null,
                TargetStartEpisode = 1,
                Providers = new List<string> { "anilist" },
                AniListId = "172463"
            }
        };

        Assert.That(OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 2, 50, "anilist"), Is.Null);
        Assert.That(OverrideResolver.Resolve(rules, null, "Bleach", 1, 50, "anilist"), Is.Null);
        Assert.That(OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 47, "anilist"), Is.Null);
    }

    [Test]
    public void Resolve_OverlappingRules_FirstEnabledRuleWins() {
        var rules = new List<EpisodeRangeOverride> {
            new() {
                Enabled = true,
                SeriesName = "JUJUTSU KAISEN",
                JellyfinSeason = 1,
                FromEpisode = 25,
                ToEpisode = 47,
                TargetStartEpisode = 1,
                Providers = new List<string> { "mal" },
                MalId = "51009",
                Label = "Rule 1"
            },
            new() {
                Enabled = true,
                SeriesName = "JUJUTSU KAISEN",
                JellyfinSeason = 1,
                FromEpisode = 40,
                ToEpisode = 60,
                TargetStartEpisode = 1,
                Providers = new List<string> { "mal" },
                MalId = "99999",
                Label = "Rule 2"
            }
        };

        var result = OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 42, "mal");

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.TargetId, Is.EqualTo("51009"));
        Assert.That(result.MappedEpisode, Is.EqualTo(18));
        Assert.That(result.MatchedLabel, Is.EqualTo("Rule 1"));
    }

    [Test]
    public void Resolve_ProviderSpecificRule_SkipsUnselectedProviders_AndValidateRejectsMissingId() {
        var rule = new EpisodeRangeOverride {
            Enabled = true,
            SeriesName = "JUJUTSU KAISEN",
            JellyfinSeason = 1,
            FromEpisode = 48,
            ToEpisode = null,
            TargetStartEpisode = 1,
            Providers = new List<string> { "anilist", "kitsu" },
            AniListId = "172463",
            KitsuId = "48000",
            MalId = "57658" // present on object, but "mal" is not in Providers
        };
        var rules = new List<EpisodeRangeOverride> { rule };

        Assert.That(OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 50, "anilist")?.TargetId, Is.EqualTo("172463"));
        Assert.That(OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 50, "kitsu")?.TargetId, Is.EqualTo("48000"));
        Assert.That(OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 50, "mal"), Is.Null);
        Assert.That(OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 50, "annict"), Is.Null);
        Assert.That(OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 50, "shikimori"), Is.Null);
        Assert.That(OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 50, "simkl"), Is.Null);
        Assert.That(OverrideResolver.ValidateRule(rule), Is.Null);

        var invalidRule = new EpisodeRangeOverride {
            Enabled = true,
            SeriesName = "JUJUTSU KAISEN",
            JellyfinSeason = 1,
            FromEpisode = 48,
            ToEpisode = null,
            TargetStartEpisode = 1,
            Providers = new List<string> { "anilist", "kitsu" },
            AniListId = "172463",
            KitsuId = ""
        };

        Assert.That(OverrideResolver.ValidateRule(invalidRule), Is.Not.Null);
    }

    [Test]
    public void Resolve_DisabledRule_IsSkipped() {
        var rules = new List<EpisodeRangeOverride> {
            new() {
                Enabled = false,
                SeriesName = "JUJUTSU KAISEN",
                JellyfinSeason = 1,
                FromEpisode = 48,
                ToEpisode = null,
                TargetStartEpisode = 1,
                Providers = new List<string> { "anilist" },
                AniListId = "172463",
                Label = "Disabled"
            },
            new() {
                Enabled = true,
                SeriesName = "JUJUTSU KAISEN",
                JellyfinSeason = 1,
                FromEpisode = 48,
                ToEpisode = null,
                TargetStartEpisode = 1,
                Providers = new List<string> { "anilist" },
                AniListId = "172464",
                Label = "Fallback Enabled"
            }
        };

        var result = OverrideResolver.Resolve(rules, null, "JUJUTSU KAISEN", 1, 50, "anilist");

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.TargetId, Is.EqualTo("172464"));
        Assert.That(result.MatchedLabel, Is.EqualTo("Fallback Enabled"));
    }

    [Test]
    public void Resolve_SeriesIdPreferredWhenPresent_AndDistinguishesSameNamedSeries() {
        Guid seriesAGuid = Guid.NewGuid();
        Guid seriesBGuid = Guid.NewGuid();

        var rules = new List<EpisodeRangeOverride> {
            new() {
                Enabled = true,
                SeriesId = seriesAGuid.ToString("N"),
                SeriesName = "Hunter x Hunter",
                JellyfinSeason = 1,
                FromEpisode = 1,
                ToEpisode = 10,
                TargetStartEpisode = 1,
                Providers = new List<string> { "anilist" },
                AniListId = "11061"
            }
        };

        var matchA = OverrideResolver.Resolve(rules, seriesAGuid.ToString("D"), "Renamed Locally", 1, 3, "anilist");
        var mismatchB = OverrideResolver.Resolve(rules, seriesBGuid.ToString("D"), "Hunter x Hunter", 1, 3, "anilist");

        Assert.That(matchA?.TargetId, Is.EqualTo("11061"));
        Assert.That(mismatchB, Is.Null);
    }

    [Test]
    public void PluginConfiguration_XmlSerialization_RoundTripsNullableToEpisode() {
        var config = new PluginConfiguration {
            EpisodeOverrides = new List<EpisodeRangeOverride> {
                new() {
                    Enabled = true,
                    SeriesName = "JUJUTSU KAISEN",
                    JellyfinSeason = 1,
                    FromEpisode = 25,
                    ToEpisode = 47,
                    TargetStartEpisode = 1,
                    Providers = new List<string> { "mal" },
                    MalId = "51009"
                },
                new() {
                    Enabled = true,
                    SeriesName = "JUJUTSU KAISEN",
                    JellyfinSeason = 1,
                    FromEpisode = 48,
                    ToEpisode = null,
                    TargetStartEpisode = 1,
                    Providers = new List<string> { "anilist" },
                    AniListId = "172463"
                }
            }
        };

        var serializer = new XmlSerializer(typeof(PluginConfiguration));
        using var writer = new StringWriter();
        serializer.Serialize(writer, config);
        string xml = writer.ToString();

        Assert.That(xml, Does.Contain("xsi:nil=\"true\""));

        using var reader = new StringReader(xml);
        var roundTripped = (PluginConfiguration)serializer.Deserialize(reader)!;

        Assert.That(roundTripped.EpisodeOverrides, Has.Count.EqualTo(2));
        Assert.That(roundTripped.EpisodeOverrides[0].ToEpisode, Is.EqualTo(47));
        Assert.That(roundTripped.EpisodeOverrides[1].ToEpisode, Is.Null);
        Assert.That(roundTripped.EpisodeOverrides[1].AniListId, Is.EqualTo("172463"));
    }

    [Test]
    public async Task UpdateProviderStatus_WhenOverrideMatches_BypassesExternalLookupAndUpdatesMappedEpisode() {
        var mockLibraryManager = new Mock<ILibraryManager>();
        BaseItem.LibraryManager = mockLibraryManager.Object;
        var seriesId = Guid.NewGuid();
        var seasonId = Guid.NewGuid();
        var series = new Series { Id = seriesId, Name = "JUJUTSU KAISEN", ProviderIds = new Dictionary<string, string>() };
        var season = new Season { Id = seasonId, IndexNumber = 1, SeriesId = seriesId };
        mockLibraryManager.Setup(m => m.GetItemById(seriesId)).Returns(series);
        mockLibraryManager.Setup(m => m.GetItemById(seasonId)).Returns(season);

        var episode = new Episode {
            Id = Guid.NewGuid(),
            Name = "Episode 58",
            SeriesName = "JUJUTSU KAISEN",
            SeriesId = seriesId,
            ParentId = seasonId,
            SeasonId = seasonId,
            IndexNumber = 58
        };

        var mockApiCallHelpers = new Mock<IApiCallHelpers>();
        mockApiCallHelpers
            .Setup(a => a.GetAnime(172463, null, false))
            .ReturnsAsync(new Anime {
                Id = 172463,
                Title = "Jujutsu Kaisen Season 3",
                NumEpisodes = 12,
                MyListStatus = new MyListStatus {
                    Status = Status.Watching,
                    NumEpisodesWatched = 10
                }
            });
        mockApiCallHelpers
            .Setup(a => a.UpdateAnime(172463, 11, Status.Watching, null, null, null, null, null, It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), true))
            .ReturnsAsync(new UpdateAnimeStatusResponse());

        var mockHttpFactory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var updater = new UpdateProviderStatus(
            mockLibraryManager.Object,
            new NullLoggerFactory(),
            new Mock<IHttpContextAccessor>().Object,
            new Mock<IServerApplicationHost>().Object,
            mockHttpFactory.Object,
            new Mock<IApplicationPaths>().Object,
            new MemoryCache(new MemoryCacheOptions()),
            new Mock<IAsyncDelayer>().Object);

        var userId = Guid.NewGuid();
        var userConfig = new UserConfig {
            UserId = userId,
            LibraryToCheck = Array.Empty<string>(),
            UserApiAuth = new[] {
                new UserApiAuth { Name = ApiName.AniList, AccessToken = "token" }
            }
        };
        var overrides = new List<EpisodeRangeOverride> {
            new() {
                Enabled = true,
                SeriesId = seriesId.ToString(),
                SeriesName = "JUJUTSU KAISEN",
                JellyfinSeason = 1,
                FromEpisode = 48,
                ToEpisode = null,
                TargetStartEpisode = 1,
                Providers = new List<string> { "anilist" },
                AniListId = "172463",
                Label = "Season 3"
            }
        };

        await updater.UpdateInternal(episode, userId, true, userConfig, overrides, mockApiCallHelpers.Object);

        mockHttpFactory.VerifyNoOtherCalls();
        mockApiCallHelpers.Verify(a => a.GetAnime(172463, null, false), Times.Once);
        mockApiCallHelpers.Verify(a => a.UpdateAnime(172463, 11, Status.Watching, null, null, null, null, null, It.IsAny<AnimeOfflineDatabaseHelpers.OfflineDatabaseResponse>(), true), Times.Once);
    }

    [Test]
    public void FileTransformationCallback_InjectsScriptOnceBeforeBodyClose() {
        const string html = "<html><body><div>app</div></body></html>";
        string first = FileTransformationCallback.TransformIndexHtml(new FileTransformationPatchPayload { Contents = html });
        string second = FileTransformationCallback.TransformIndexHtml(new FileTransformationPatchPayload { Contents = first });

        Assert.That(first, Does.Contain("../AniSync/override-button.js"));
        Assert.That(first, Does.EndWith("</body></html>"));
        Assert.That(second, Is.EqualTo(first));
    }
}
