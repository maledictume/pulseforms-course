using MassTransit;
namespace PulseForms.Api;
// Must share the scoped DbContext and transaction with the caller: state and bus outbox commit together.
public sealed class SurveyWriter(ApiDb db, IPublishEndpoint bus, TimeProvider clock)
{
    public async Task Save(Survey survey, CancellationToken ct, bool vote = false)
    {
        survey.Version++; survey.UpdatedAt = clock.GetUtcNow();
        await bus.Publish(survey.Event(vote, clock.GetUtcNow()), ct);
        await db.SaveChangesAsync(ct);
    }
}
