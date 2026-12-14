# Third-party notices

Sashimi Lists is MIT-licensed (see [LICENSE](LICENSE)). The release zip holds
only `Jellyfin.Plugin.SashimiLists.dll` and `Jellyfin.Plugin.SashimiLists.Core.dll`;
no third-party code or data ships inside it. The plugin builds on, or contacts
at runtime, the projects and services below. Each keeps its own license and
terms, and none of them endorses this plugin.

## Software

| Project | How Sashimi Lists uses it | License |
|---|---|---|
| [Jellyfin](https://github.com/jellyfin/jellyfin) | Host server; the plugin compiles against the `Jellyfin.Controller` package and runs inside Jellyfin. Search and details use Jellyfin's metadata provider manager. | GPL-2.0 |

Used only to build and test (not shipped): [xUnit.net](https://github.com/xunit/xunit)
and xunit.runner.visualstudio (Apache-2.0), [coverlet](https://github.com/coverlet-coverage/coverlet)
(MIT), [Microsoft.NET.Test.Sdk](https://github.com/microsoft/vstest) (MIT).

CI uses these GitHub Actions, all MIT-licensed and pinned to commit SHAs:
[actions/checkout](https://github.com/actions/checkout),
[actions/setup-dotnet](https://github.com/actions/setup-dotnet),
[actions/create-github-app-token](https://github.com/actions/create-github-app-token),
[actions/upload-artifact](https://github.com/actions/upload-artifact),
[actions/download-artifact](https://github.com/actions/download-artifact),
[softprops/action-gh-release](https://github.com/softprops/action-gh-release) and
[dependabot/fetch-metadata](https://github.com/dependabot/fetch-metadata).

## Data and services

| Source | How Sashimi Lists uses it | Terms |
|---|---|---|
| [plex.tv](https://www.plex.tv/) (Plex, Inc.): `plex.tv`, `discover.provider.plex.tv`, `metadata.provider.plex.tv` | Optional, per user: with a user's own Plex token the plugin reads their account name, reads and edits their Plex watchlist, and looks up TMDB/TVDB/IMDb ids for watchlist titles | [Plex Terms of Service](https://www.plex.tv/about/privacy-legal/plex-terms-of-service/) |
| [TMDB](https://www.themoviedb.org/) and any other metadata provider enabled in Jellyfin | Watchlist search and details, through Jellyfin's own providers and the server's API settings. Poster and backdrop URLs (for example image.tmdb.org) are passed to clients, which load them directly. | [TMDB API Terms of Use](https://www.themoviedb.org/api-terms-of-use). This product uses the TMDB API but is not endorsed or certified by TMDB. |
| [TheTVDB](https://thetvdb.com/), [IMDb](https://www.imdb.com/) | Their ids, as stored by Jellyfin or returned by providers, identify Watchlist titles | Ids only; no data is fetched from them by this plugin |

The **Requests address** setting (a Seerr or Jellyseerr URL) is only handed to
Sashimi clients; the plugin never contacts it.
