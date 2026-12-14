# Security policy

The plugin runs inside your Jellyfin server, adds API routes that any signed-in
user can call, and stores each linked user's Plex token on disk, so security
reports matter.

## Reporting a vulnerability

Please **don't open a public issue.** Report it privately through
[GitHub's security advisories](https://github.com/bitstorm-labs/jellyfin-plugin-sashimi-lists/security/advisories/new).
You'll get a reply within a few days, and credit in the release notes if you'd
like it.

Things we especially want to hear about: one user reading or changing another
user's Watchlist, Wrapped or playlists; a non-admin reaching an admin route; a
Plex token or API key showing up in a response, URL or log.

## Supported versions

Only the latest release gets fixes. Jellyfin offers updates through the plugin
catalog.

## Problems in other projects

Vulnerabilities in [Jellyfin](https://github.com/jellyfin/jellyfin/security)
belong with that project. Tell us too if it affects how this plugin uses it.
