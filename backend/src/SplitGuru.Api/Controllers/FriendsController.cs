using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SplitGuru.Api.Extensions;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Services;

namespace SplitGuru.Api.Controllers;

[ApiController]
[Authorize]
public sealed class FriendsController : ControllerBase
{
    private readonly FriendService _friends;
    private readonly BalanceQueryService _balances;

    public FriendsController(FriendService friends, BalanceQueryService balances)
    {
        _friends = friends;
        _balances = balances;
    }

    [HttpGet("/api/friends")]
    [HttpGet("/api/v1/friends")]
    public async Task<ActionResult<IReadOnlyList<FriendDto>>> ListFriends(CancellationToken ct)
    {
        return Ok(await _friends.ListFriendsAsync(User.GetRequiredUserId(), ct));
    }

    [HttpGet("/api/friends/search")]
    [HttpGet("/api/v1/friends/search")]
    public async Task<ActionResult<IReadOnlyList<UserSummaryDto>>> SearchUsers([FromQuery] string q, CancellationToken ct)
    {
        return Ok(await _friends.SearchUsersAsync(User.GetRequiredUserId(), q, ct));
    }

    [HttpGet("/api/friend-requests")]
    [HttpGet("/api/v1/friend-requests")]
    public async Task<ActionResult<IReadOnlyList<FriendRequestDto>>> ListRequests(CancellationToken ct)
    {
        return Ok(await _friends.ListFriendRequestsAsync(User.GetRequiredUserId(), ct));
    }

    [HttpPost("/api/friend-requests")]
    [HttpPost("/api/v1/friend-requests")]
    public async Task<ActionResult<FriendRequestDto>> SendRequest([FromBody] SendFriendRequestDto request, CancellationToken ct)
    {
        var created = await _friends.SendFriendRequestAsync(User.GetRequiredUserId(), request, ct);
        return Created($"/api/friend-requests/{created.RequestId}", created);
    }

    [HttpPost("/api/friend-requests/{id}/accept")]
    [HttpPost("/api/v1/friend-requests/{id}/accept")]
    public async Task<ActionResult<FriendDto>> AcceptRequest(string id, CancellationToken ct)
    {
        return Ok(await _friends.AcceptFriendRequestAsync(User.GetRequiredUserId(), id, ct));
    }

    [HttpPost("/api/friend-requests/{id}/reject")]
    [HttpPost("/api/v1/friend-requests/{id}/reject")]
    public async Task<IActionResult> RejectRequest(string id, CancellationToken ct)
    {
        await _friends.RejectFriendRequestAsync(User.GetRequiredUserId(), id, ct);
        return NoContent();
    }

    [HttpDelete("/api/friends/{userId}")]
    [HttpDelete("/api/v1/friends/{userId}")]
    public async Task<IActionResult> RemoveFriend(string userId, CancellationToken ct)
    {
        await _friends.RemoveFriendAsync(User.GetRequiredUserId(), userId, ct);
        return NoContent();
    }

    [HttpGet("/api/friends/{userId}/balance")]
    [HttpGet("/api/v1/friends/{userId}/balance")]
    public async Task<ActionResult<FriendDetailBalanceDto>> GetFriendBalance(string userId, CancellationToken ct)
    {
        return Ok(await _balances.GetFriendBalanceAsync(User.GetRequiredUserId(), userId, ct));
    }
}
