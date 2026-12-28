[![Issues](https://img.shields.io/github/issues/Marf4h/JellyFin-Ani-FORKSync.svg?style=flat-square&logo=github&logoColor=white)](https://github.com/Marf4h/JellyFin-Ani-FORKSync/issues)

# JellyFin-Ani-FORKSync

**JellyFin-Ani-FORKSync** is a Fork of <a href="https://github.com/vosmiic/jellyfin-ani-sync">**Ani-Sync Jellyfin Plugin**</a> that consists of changes and features that I want to add on my own. That is mostly born out of IMDb/TMDb merging all seasons of shows like JJK into Season 1 :sob:

BUT WHATEVER IDC THIS IS MY FORK MWAHAHA


But let me be fr rn this plugin is <u>GOATED</u>


## What are the changes from the original Ani-Sync?

#### New-Feature :

Added **Manual Episode Range Overrides** inside the plugin config page so you can map specific Jellyfin episode ranges directly to the right season/entry (including open-ended ranges for still-airing shows where the `.mkv` isn't even on your drive yet).

- Supports all 6 Ani-Sync providers (**MyAnimeList**, **AniList**, **Kitsu**, **Annict**, **Shikimori**, and **Simkl**) with multi-select toggles and mandatory ID inputs for each provider you enable.
- Checked before `anime-list-full.xml` and the ARM server so weird/merged season numbering doesn't break tracking.

#### New-Feature (Optional) :

Added a **Series-Page Shortcut Button** (via [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation)) right next to Play / Played / Favorite on an anime's main page that jumps straight to the Episode Overrides UI pre-filled with that show.

- Includes an HTML-only guard so it won't inject into JS chunks and break the web video player.

## Support the Original Creators

The original Github [Repo](https://github.com/vosmiic/jellyfin-ani-sync)

Got feature ideas or bugs for the upstream plugin? Open a [Discussion](https://github.com/vosmiic/jellyfin-ani-sync/discussions/new/choose) on the original repo.

Check out the upstream [Wiki](https://github.com/vosmiic/jellyfin-ani-sync/wiki) for setup instructions.