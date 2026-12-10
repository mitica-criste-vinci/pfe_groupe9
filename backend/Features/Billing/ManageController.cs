using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

/// <summary>Gestion des abonnements, des formules et des activités (gestionnaires).</summary>
[ApiController]
[Route("api/manage")]
[Authorize(Roles = BillingRoles.Managers)]
public sealed class ManageController(ISubscriptionManagementService manage, ScheduleManagementService schedules) : ControllerBase
{
    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog(CancellationToken ct) => Ok(await manage.GetCatalog(ct));

    [HttpPost("activities")]
    public async Task<IActionResult> CreateActivity(CreateActivityRequest request, CancellationToken ct) =>
        this.ToActionResult(await manage.CreateActivity(request, ct));

    [HttpPut("activities/{id:int}")]
    public async Task<IActionResult> UpdateActivity(int id, ActivityRequest request, CancellationToken ct) =>
        this.ToActionResult(await manage.UpdateActivity(id, request, ct));

    // Page de présentation : le gestionnaire travaille sur un brouillon, visible en aperçu ;
    // les clients gardent la page publiée jusqu’à la publication.
    [HttpPut("activities/{id:int}/presentation/draft")]
    public async Task<IActionResult> SavePresentationDraft(int id, PresentationDto presentation, CancellationToken ct) =>
        this.ToActionResult(await manage.SavePresentationDraft(id, presentation, ct));

    [HttpPost("activities/{id:int}/presentation/publish")]
    public async Task<IActionResult> PublishPresentationDraft(int id, CancellationToken ct) =>
        this.ToActionResult(await manage.PublishPresentationDraft(id, ct));

    [HttpDelete("activities/{id:int}/presentation/draft")]
    public async Task<IActionResult> DiscardPresentationDraft(int id, CancellationToken ct) =>
        this.ToActionResult(await manage.DiscardPresentationDraft(id, ct));

    // Horaires hebdomadaires : les séances futures suivent automatiquement ces créneaux.
    [HttpGet("schedules")]
    public async Task<IActionResult> GetSchedules([FromQuery] int? activityId, CancellationToken ct) =>
        Ok(await schedules.GetSchedules(activityId, ct));

    [HttpPost("schedules")]
    public async Task<IActionResult> CreateSchedule(ScheduleRequest request, CancellationToken ct) =>
        this.ToActionResult(await schedules.Create(request, ct));

    [HttpPut("schedules/{id:int}")]
    public async Task<IActionResult> UpdateSchedule(int id, ScheduleRequest request, CancellationToken ct) =>
        this.ToActionResult(await schedules.Update(id, request, ct));

    [HttpDelete("schedules/{id:int}")]
    public async Task<IActionResult> DeleteSchedule(int id, CancellationToken ct) =>
        this.ToActionResult(await schedules.Delete(id, ct));

    [HttpPost("plans")]
    public async Task<IActionResult> CreatePlan(PlanRequest request, CancellationToken ct) =>
        this.ToActionResult(await manage.CreatePlan(request, ct));

    [HttpPut("plans/{id:int}")]
    public async Task<IActionResult> UpdatePlan(int id, PlanRequest request, CancellationToken ct) =>
        this.ToActionResult(await manage.UpdatePlan(id, request, ct));

    [HttpDelete("plans/{id:int}")]
    public async Task<IActionResult> RemovePlan(int id, CancellationToken ct) =>
        this.ToActionResult(await manage.RemovePlan(id, ct));

    [HttpGet("subscriptions")]
    public async Task<IActionResult> GetBoard(
        [FromQuery] string? filter, [FromQuery] int? activityId, [FromQuery] string? search, CancellationToken ct) =>
        Ok(await manage.GetBoard(filter, activityId, search, ct));

    [HttpPost("subscriptions/{id:int}/credits")]
    public async Task<IActionResult> AdjustCredits(int id, AdjustCreditsRequest request, CancellationToken ct)
    {
        var staffId = this.UserId();
        if (staffId is null) return Unauthorized();
        return this.ToActionResult(await manage.AdjustCredits(id, request, staffId, ct));
    }

    [HttpGet("journal")]
    public async Task<IActionResult> GetJournal(
        [FromQuery] int? subscriptionId, [FromQuery] string? userId, [FromQuery] int take = 100, CancellationToken ct = default) =>
        Ok(await manage.GetJournal(subscriptionId, userId, take, ct));
}
