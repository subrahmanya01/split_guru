using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SplitGuru.Api.Extensions;
using SplitGuru.Application.Common;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Services;

namespace SplitGuru.Api.Controllers;

[ApiController]
[Authorize]
public sealed class ReportsAndDashboardController : ControllerBase
{
    private readonly ReportAndDashboardService _reports;

    public ReportsAndDashboardController(ReportAndDashboardService reports)
    {
        _reports = reports;
    }

    [HttpGet("/api/dashboard")]
    [HttpGet("/api/v1/dashboard")]
    public async Task<ActionResult<DashboardDto>> GetDashboard(
        [FromQuery] string? fromDate = null,
        [FromQuery] string? toDate = null,
        [FromQuery] string? groupId = null,
        CancellationToken ct = default)
    {
        return Ok(await _reports.GetDashboardAsync(User.GetRequiredUserId(), fromDate, toDate, groupId, ct));
    }

    [HttpGet("/api/search")]
    [HttpGet("/api/v1/search")]
    public async Task<ActionResult<GlobalSearchResultDto>> Search([FromQuery] string q, CancellationToken ct)
    {
        return Ok(await _reports.SearchAsync(User.GetRequiredUserId(), q, ct));
    }

    [HttpGet("/api/reports/summary")]
    [HttpGet("/api/v1/reports/summary")]
    public async Task<ActionResult<ReportSummaryDto>> GetSummary(
        [FromQuery] string? fromDate = null,
        [FromQuery] string? toDate = null,
        [FromQuery] string? groupId = null,
        CancellationToken ct = default)
    {
        return Ok(await _reports.GetReportSummaryAsync(User.GetRequiredUserId(), fromDate, toDate, groupId, ct));
    }

    [HttpGet("/api/reports/monthly")]
    [HttpGet("/api/v1/reports/monthly")]
    public async Task<ActionResult<IReadOnlyList<MonthlyReportRowDto>>> GetMonthly(
        [FromQuery] string? fromDate = null,
        [FromQuery] string? toDate = null,
        [FromQuery] string? groupId = null,
        CancellationToken ct = default)
    {
        var summary = await _reports.GetReportSummaryAsync(User.GetRequiredUserId(), fromDate, toDate, groupId, ct);
        return Ok(summary.Monthly);
    }

    [HttpGet("/api/reports/categories")]
    [HttpGet("/api/v1/reports/categories")]
    public async Task<ActionResult<IReadOnlyList<CategoryReportRowDto>>> GetCategories(
        [FromQuery] string? fromDate = null,
        [FromQuery] string? toDate = null,
        [FromQuery] string? groupId = null,
        CancellationToken ct = default)
    {
        var summary = await _reports.GetReportSummaryAsync(User.GetRequiredUserId(), fromDate, toDate, groupId, ct);
        return Ok(summary.Categories);
    }

    [HttpGet("/api/reports/export")]
    [HttpGet("/api/v1/reports/export")]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] string? fromDate = null,
        [FromQuery] string? toDate = null,
        [FromQuery] string? groupId = null,
        CancellationToken ct = default)
    {
        var csv = await _reports.ExportExpensesCsvAsync(User.GetRequiredUserId(), fromDate, toDate, groupId, ct);
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(csv);
        var bytes = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, bytes, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, bytes, preamble.Length, body.Length);
        return File(bytes, "text/csv; charset=utf-8", $"splitguru-expenses-{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}

[ApiController]
[Authorize(Roles = "SystemAdmin")]
public sealed class AdminController : ControllerBase
{
    private readonly AdminService _admin;

    public AdminController(AdminService admin)
    {
        _admin = admin;
    }

    [HttpGet("/api/admin/users")]
    [HttpGet("/api/v1/admin/users")]
    public async Task<ActionResult<PagedResult<AdminUserDto>>> ListUsers(
        [FromQuery] string? q = null,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        return Ok(await _admin.ListUsersAsync(q, pageSize, continuationToken, ct));
    }

    [HttpPost("/api/admin/users/{userId}/suspension")]
    [HttpPost("/api/v1/admin/users/{userId}/suspension")]
    public async Task<ActionResult<AdminUserDto>> SetSuspension(
        string userId,
        [FromBody] AdminSuspendUserRequest request,
        CancellationToken ct)
    {
        return Ok(await _admin.SetSuspensionAsync(User.GetRequiredUserId(), userId, request, ct));
    }

    [HttpGet("/api/admin/audit-events")]
    [HttpGet("/api/v1/admin/audit-events")]
    public async Task<ActionResult<PagedResult<AuditEventDto>>> ListAuditEvents(
        [FromQuery] string? aggregateType = null,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        return Ok(await _admin.ListAuditEventsAsync(aggregateType, pageSize, continuationToken, ct));
    }
}
