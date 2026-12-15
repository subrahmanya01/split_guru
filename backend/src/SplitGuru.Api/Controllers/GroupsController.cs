using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SplitGuru.Api.Extensions;
using SplitGuru.Application.Common;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Services;

namespace SplitGuru.Api.Controllers;

[ApiController]
[Authorize]
public sealed class GroupsController : ControllerBase
{
    private readonly GroupService _groups;
    private readonly ExpenseService _expenses;
    private readonly BalanceQueryService _balances;

    public GroupsController(GroupService groups, ExpenseService expenses, BalanceQueryService balances)
    {
        _groups = groups;
        _expenses = expenses;
        _balances = balances;
    }

    [HttpGet("/api/groups")]
    [HttpGet("/api/v1/groups")]
    public async Task<ActionResult<IReadOnlyList<GroupDto>>> ListGroups([FromQuery] bool includeArchived = true, CancellationToken ct = default)
    {
        return Ok(await _groups.ListUserGroupsAsync(User.GetRequiredUserId(), includeArchived, ct));
    }

    [HttpPost("/api/groups")]
    [HttpPost("/api/v1/groups")]
    public async Task<ActionResult<GroupDetailDto>> CreateGroup([FromBody] CreateGroupRequest request, CancellationToken ct)
    {
        var created = await _groups.CreateGroupAsync(User.GetRequiredUserId(), request, ct);
        return Created($"/api/groups/{created.Id}", created);
    }

    [HttpGet("/api/groups/{groupId}")]
    [HttpGet("/api/v1/groups/{groupId}")]
    public async Task<ActionResult<GroupDetailDto>> GetGroup(string groupId, CancellationToken ct)
    {
        return Ok(await _groups.GetGroupDetailAsync(User.GetRequiredUserId(), groupId, ct));
    }

    [HttpPut("/api/groups/{groupId}")]
    [HttpPut("/api/v1/groups/{groupId}")]
    public async Task<ActionResult<GroupDetailDto>> UpdateGroup(string groupId, [FromBody] UpdateGroupRequest request, CancellationToken ct)
    {
        return Ok(await _groups.UpdateGroupAsync(User.GetRequiredUserId(), groupId, request, ct));
    }

    [HttpDelete("/api/groups/{groupId}")]
    [HttpDelete("/api/v1/groups/{groupId}")]
    public async Task<IActionResult> DeleteGroup(string groupId, CancellationToken ct)
    {
        await _groups.DeleteGroupAsync(User.GetRequiredUserId(), groupId, ct);
        return NoContent();
    }

    [HttpPost("/api/groups/{groupId}/archive")]
    [HttpPost("/api/v1/groups/{groupId}/archive")]
    public async Task<ActionResult<GroupDetailDto>> ArchiveGroup(string groupId, CancellationToken ct)
    {
        return Ok(await _groups.SetArchiveStateAsync(User.GetRequiredUserId(), groupId, archive: true, ct));
    }

    [HttpPost("/api/groups/{groupId}/restore")]
    [HttpPost("/api/v1/groups/{groupId}/restore")]
    public async Task<ActionResult<GroupDetailDto>> RestoreGroup(string groupId, CancellationToken ct)
    {
        return Ok(await _groups.SetArchiveStateAsync(User.GetRequiredUserId(), groupId, archive: false, ct));
    }

    [HttpGet("/api/groups/{groupId}/members")]
    [HttpGet("/api/v1/groups/{groupId}/members")]
    public async Task<ActionResult<IReadOnlyList<GroupMemberDto>>> ListMembers(string groupId, CancellationToken ct)
    {
        return Ok(await _groups.ListMembersAsync(User.GetRequiredUserId(), groupId, ct));
    }

    [HttpPost("/api/groups/{groupId}/members")]
    [HttpPost("/api/v1/groups/{groupId}/members")]
    public async Task<ActionResult<GroupMemberDto>> AddMember(string groupId, [FromBody] AddGroupMemberRequest request, CancellationToken ct)
    {
        var member = await _groups.AddMemberAsync(User.GetRequiredUserId(), groupId, request, ct);
        return Created($"/api/groups/{groupId}/members", member);
    }

    [HttpPut("/api/groups/{groupId}/members/{userId}/role")]
    [HttpPut("/api/v1/groups/{groupId}/members/{userId}/role")]
    public async Task<ActionResult<GroupMemberDto>> UpdateMemberRole(
        string groupId,
        string userId,
        [FromBody] UpdateMemberRoleRequest request,
        CancellationToken ct)
    {
        return Ok(await _groups.UpdateMemberRoleAsync(User.GetRequiredUserId(), groupId, userId, request, ct));
    }

    [HttpDelete("/api/groups/{groupId}/members/{userId}")]
    [HttpDelete("/api/v1/groups/{groupId}/members/{userId}")]
    public async Task<IActionResult> RemoveMember(string groupId, string userId, CancellationToken ct)
    {
        await _groups.RemoveMemberAsync(User.GetRequiredUserId(), groupId, userId, ct);
        return NoContent();
    }

    [HttpPost("/api/groups/{groupId}/leave")]
    [HttpPost("/api/v1/groups/{groupId}/leave")]
    public async Task<IActionResult> LeaveGroup(string groupId, CancellationToken ct)
    {
        await _groups.LeaveGroupAsync(User.GetRequiredUserId(), groupId, ct);
        return NoContent();
    }

    [HttpGet("/api/groups/{groupId}/balances")]
    [HttpGet("/api/v1/groups/{groupId}/balances")]
    public async Task<ActionResult<GroupBalancesDto>> GetGroupBalances(string groupId, CancellationToken ct)
    {
        return Ok(await _balances.GetGroupBalancesAsync(User.GetRequiredUserId(), groupId, ct));
    }

    [HttpGet("/api/groups/{groupId}/expenses")]
    [HttpGet("/api/v1/groups/{groupId}/expenses")]
    public async Task<ActionResult<PagedResult<ExpenseDto>>> GetGroupExpenses(
        string groupId,
        [FromQuery] bool includeReversed = false,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        return Ok(await _expenses.ListExpensesAsync(User.GetRequiredUserId(), new ExpenseFilterQuery(
            GroupId: groupId,
            IncludeReversed: includeReversed,
            PageSize: pageSize,
            ContinuationToken: continuationToken), ct));
    }

    [HttpGet("/api/groups/{groupId}/activity")]
    [HttpGet("/api/v1/groups/{groupId}/activity")]
    public async Task<ActionResult<IReadOnlyList<AuditEventDto>>> GetGroupActivity(string groupId, CancellationToken ct)
    {
        return Ok(await _groups.GetActivityAsync(User.GetRequiredUserId(), groupId, ct));
    }
}
