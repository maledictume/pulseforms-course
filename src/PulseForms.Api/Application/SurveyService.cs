using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
namespace PulseForms.Api;

public sealed class SurveyService(ApiDb db, SurveyStore store, SurveyWriter writer, IPublishEndpoint bus, TimeProvider clock)
{
    public Task<List<SurveySummary>> List(Guid actor, CancellationToken ct) => db.Surveys.AsNoTracking().Where(s => s.OwnerId == actor)
        .OrderByDescending(s => s.UpdatedAt).Take(200).Select(s => new SurveySummary(s.Id, s.Title, s.Status, s.ResponseCount, s.UpdatedAt, s.Version, s.Listed)).ToListAsync(ct);
    public async Task<SurveyDetail> Get(Guid id, Guid actor, CancellationToken ct) => SurveyDetail.From(await store.Owned(id, actor, ct));
    public async Task<SurveyDetail> Create(SurveyDefinition definition, Guid actor, CancellationToken ct)
    {
        SurveyRules.Validate(definition);
        var survey = new Survey { OwnerId = actor, Definition = definition, CreatedAt = clock.GetUtcNow(), UpdatedAt = clock.GetUtcNow() };
        db.Surveys.Add(survey); await bus.Publish(survey.Event(occurredAt: clock.GetUtcNow()), ct); await db.SaveChangesAsync(ct);
        return SurveyDetail.From(survey);
    }
    public async Task<SurveyDetail> Update(Guid id, UpdateSurvey input, Guid actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await store.Lock(id, ct); SurveyPolicy.DemandOwner(s.OwnerId, actor); SurveyPolicy.DemandVersion(s.Version, input.Version);
        SurveyPolicy.DemandEdit(s.Status, s.ResponseCount, s.Definition, input.Definition);
        s.Definition = input.Definition; await writer.Save(s, ct); await tx.CommitAsync(ct); return SurveyDetail.From(s);
    }
    public async Task<SurveyDetail> ChangeStatus(Guid id, ChangeStatus input, Guid actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await store.Lock(id, ct); SurveyPolicy.DemandOwner(s.OwnerId, actor); SurveyPolicy.DemandVersion(s.Version, input.Version);
        SurveyPolicy.DemandTransition(s.Status, input.Status, s.Definition, clock.GetUtcNow());
        s.Status = input.Status; await writer.Save(s, ct); await tx.CommitAsync(ct); return SurveyDetail.From(s);
    }
    public async Task Archive(Guid id, Guid? actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await store.Lock(id, ct); if (actor is not null) SurveyPolicy.DemandOwner(s.OwnerId, actor.Value);
        s.Status = SurveyStatus.Archived; await writer.Save(s, ct); await tx.CommitAsync(ct);
    }
    public async Task<SurveyDetail> Duplicate(Guid id, Guid actor, CancellationToken ct)
    {
        var s = await store.Owned(id, actor, ct); var d = s.Definition;
        return await Create(d with { Title = d.Title[..Math.Min(d.Title.Length, 190)] + " — копия", ClosesAt = null, Listed = false }, actor, ct);
    }
    // Consumer outbox owns this transaction. Do not create an independent transaction here.
    public async Task CloseAtDeadline(Guid id, DateTimeOffset deadline, CancellationToken ct)
    {
        var s = await store.Lock(id, ct);
        if (s.Status != SurveyStatus.Published || s.Definition.ClosesAt?.ToUnixTimeMilliseconds() != deadline.ToUnixTimeMilliseconds() || deadline > clock.GetUtcNow()) return;
        s.Status = SurveyStatus.Closed; await writer.Save(s, ct);
    }
}
