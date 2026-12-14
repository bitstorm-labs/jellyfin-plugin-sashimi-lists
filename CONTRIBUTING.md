# Contributing

Thanks for helping. Bug reports, fixes and ideas are all welcome.

## Reporting a bug

Open an [issue](https://github.com/bitstorm-labs/jellyfin-plugin-sashimi-lists/issues/new/choose)
with your plugin and Jellyfin versions, how Jellyfin is installed (Docker, Linux
package, Windows…), the client you used, and the `Jellyfin.Plugin.SashimiLists`
lines from the Jellyfin log. Please remove server addresses, API keys and Plex
tokens before posting.

## Code changes

1. Fork, branch, and keep the change focused on one thing.
2. Build and test with the .NET 10 SDK (plus the .NET 9 runtime for the tests):
   ```sh
   dotnet test tests/Jellyfin.Plugin.SashimiLists.Core.Tests
   dotnet build src/Jellyfin.Plugin.SashimiLists -c Release -warnaserror
   ```
3. Put rules in `Jellyfin.Plugin.SashimiLists.Core` and add a test that fails
   without your change. The plugin project should only adapt Jellyfin and
   plex.tv to those rules.
4. If you change an endpoint, update its section in the README; Sashimi clients
   are built against it.
5. Open a pull request against `main` describing what changed and why. CI must
   pass.

House rules the code relies on:

- Every route acts on the signed-in caller only. No user id in a route, and
  admin-only actions check for an administrator.
- Never log or return a Plex token or API key. Tokens go in headers, never URLs.
- A failed plex.tv call never deletes anything on either side.
- Keep the JSON contract backward compatible: add fields, don't rename or
  remove them.

By contributing you agree your contribution is licensed under the
[MIT License](LICENSE) and that you'll follow the [Code of Conduct](CODE_OF_CONDUCT.md).
