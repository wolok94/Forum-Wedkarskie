using System.Security.Claims;
using backend.Authorization;
using backend.DTOs.Reports;
using backend.Entities.Enums;
using backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController(IReportService reportService) : ControllerBase
{
    // zgłaszanie – każdy zalogowany
    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Create(CreateReportRequest request)
    {
        var reporterId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await reportService.CreateAsync(request, reporterId);

        if (result.Success) return Ok(result.Report);
        if (result.NotFound) return NotFound(new { error = result.Error });
        if (result.Conflict) return Conflict(new { error = result.Error });
        return BadRequest(new { error = result.Error });
    }

    // obsługa zgłoszeń – tylko moderator i admin
    [HttpGet]
    [Authorize(Policy = Policies.ModeratorOrAdmin)]
    public async Task<IActionResult> GetAll([FromQuery] ReportStatus? status)
        => Ok(await reportService.GetAsync(status));

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = Policies.ModeratorOrAdmin)]
    public async Task<IActionResult> UpdateStatus(Guid id, UpdateReportStatusRequest request)
    {
        var reviewerId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await reportService.UpdateStatusAsync(id, request, reviewerId);

        if (result.Success) return Ok(result.Report);
        if (result.NotFound) return NotFound(new { error = result.Error });
        return BadRequest(new { error = result.Error });
    }

    [HttpPatch("{id:guid}/remove-content")]
    [Authorize(Policy = Policies.ModeratorOrAdmin)]
    public async Task<IActionResult> RemoveContent(Guid id)
    {
        var moderatorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await reportService.RemoveContentAsync(id, moderatorId);

        if (result.Success) return Ok(result.Report);
        if (result.NotFound) return NotFound(new { error = result.Error });
        return BadRequest(new { error = result.Error });
    }
}