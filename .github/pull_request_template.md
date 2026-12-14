## What and why

## Checklist

- [ ] `dotnet test tests/Jellyfin.Plugin.SashimiLists.Core.Tests` passes, and there's a test that fails without this change
- [ ] Routes still act on the signed-in caller only; no token or API key is logged or returned
- [ ] README updated if an endpoint or setting changed
