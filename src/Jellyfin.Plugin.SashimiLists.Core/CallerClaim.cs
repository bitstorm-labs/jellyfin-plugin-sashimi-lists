namespace Jellyfin.Plugin.SashimiLists.Core;

/// <summary>The signed-in user behind a request, from Jellyfin's <c>Jellyfin-UserId</c> claim.</summary>
public static class CallerClaim
{
    /// <summary>
    /// The user id in the claim. False when it is missing, malformed, or the empty
    /// Guid (an API key with no user), so callers never pass it to
    /// <c>UserManager.GetUserById</c>, which throws on an empty Guid.
    /// </summary>
    public static bool TryParse(string? claim, out Guid userId)
        => Guid.TryParse(claim, out userId) && userId != Guid.Empty;

    /// <summary>
    /// A request made with a server API key, which Jellyfin gives the Administrator role:
    /// the <c>Jellyfin-IsApiKey</c> claim is true and the caller is in that role.
    /// </summary>
    public static bool IsAdminApiKey(string? isApiKeyClaim, bool inAdministratorRole)
        => inAdministratorRole && bool.TryParse(isApiKeyClaim, out var isKey) && isKey;
}
