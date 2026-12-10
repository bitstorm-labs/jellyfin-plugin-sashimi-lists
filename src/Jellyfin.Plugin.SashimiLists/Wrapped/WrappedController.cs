using System.Net.Mime;
using System.Security.Claims;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.SashimiLists.Core;
using Jellyfin.Plugin.SashimiLists.Core.Watchlist;
using Jellyfin.Plugin.SashimiLists.Core.Wrapped;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SashimiLists.Wrapped;

/// <summary>
/// Sashimi Wrapped: the caller's own year in review, plus an admin-only import of
/// past history. Responses are camelCase (<see cref="WrappedContract"/>).
/// </summary>
[ApiController]
[Authorize]
[Route("SashimiLists/Wrapped")]
[Produces(MediaTypeNames.Application.Json)]
public class WrappedController : ControllerBase
{
    // Jellyfin.Api.Constants.InternalClaimTypes.UserId; Jellyfin.Api isn't a plugin reference.
    private const string UserIdClaim = "Jellyfin-UserId";

    // Jellyfin.Api.Constants.InternalClaimTypes.IsApiKey and UserRoles.Administrator.
    private const string IsApiKeyClaim = "Jellyfin-IsApiKey";
    private const string AdministratorRole = "Administrator";

    private const int MinYear = 1970;
    private const int MaxYear = 9998;

    private readonly IPlayStore _store;
    private readonly IUserManager _userManager;
    private readonly IClock _clock;
    private readonly ILogger<WrappedController> _logger;

    public WrappedController(IPlayStore store, IUserManager userManager, IClock clock, ILogger<WrappedController> logger)
    {
        _store = store;
        _userManager = userManager;
        _clock = clock;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Get([FromQuery] int? year, [FromQuery] string? tz)
    {
        if (!TryGetCaller(out var user, out var isAdmin))
        {
            return Unauthorized();
        }

        if (year is < MinYear or > MaxYear)
        {
            return BadRequest($"year must be between {MinYear} and {MaxYear}.");
        }

        var (resolvedYear, window) = WrappedWindow.For(DateOnly.FromDateTime(_clock.Now.LocalDateTime), year);
        var zone = WrappedWindow.ZoneOr(tz, TimeZoneInfo.Local);
        var shows = window.Open || isAdmin;
        var stats = shows
            ? WrappedCalculator.Compute(_store.Read(user, resolvedYear), resolvedYear, zone)
            : null;
        var pastYears = shows ? WrappedYears.Past(_store, user, resolvedYear, zone) : [];
        return Json(WrappedContract.ToDto(resolvedYear, window, isAdmin, stats, pastYears));
    }

    [HttpPost("Import")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult Import([FromBody] ImportPlayDto[]? plays)
    {
        if (!TryGetAdminOrApiKey(out var isAdmin))
        {
            return Unauthorized();
        }

        if (!isAdmin)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        var cutOver = _store.CutOver;
        var (accepted, rejected) = ImportBatch.Validate(
            plays ?? [],
            id => _userManager.GetUserById(id) is not null,
            cutOver);

        var added = 0;
        foreach (var group in accepted.GroupBy(a => a.User))
        {
            added += _store.AddMany(group.Key, group.Select(g => g.Play));
        }

        _logger.LogInformation(
            "Wrapped import: {Added} added, {Skipped} already present, {Rejected} rejected",
            added,
            accepted.Count - added,
            rejected.Count);
        return Json(new { added, skipped = accepted.Count - added, rejected, cutOver });
    }

    [HttpGet("CutOver")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult CutOver()
    {
        if (!TryGetAdminOrApiKey(out var isAdmin))
        {
            return Unauthorized();
        }

        return isAdmin ? Json(new { cutOver = _store.CutOver }) : StatusCode(StatusCodes.Status403Forbidden);
    }

    private static JsonResult Json(object value)
        => new(value, WrappedContract.JsonOptions) { StatusCode = StatusCodes.Status200OK };

    /// <summary>A signed-in user (admin or not), or the server's API key, which counts as admin.</summary>
    private bool TryGetAdminOrApiKey(out bool isAdmin)
    {
        if (CallerClaim.IsAdminApiKey(User.FindFirstValue(IsApiKeyClaim), User.IsInRole(AdministratorRole)))
        {
            isAdmin = true;
            return true;
        }

        return TryGetCaller(out _, out isAdmin);
    }

    private bool TryGetCaller(out Guid user, out bool isAdmin)
    {
        user = Guid.Empty;
        isAdmin = false;
        if (!CallerClaim.TryParse(User.FindFirstValue(UserIdClaim), out var userId))
        {
            return false;
        }

        var account = _userManager.GetUserById(userId);
        if (account is null)
        {
            return false;
        }

        user = userId;
        isAdmin = account.HasPermission(PermissionKind.IsAdministrator);
        return true;
    }
}
