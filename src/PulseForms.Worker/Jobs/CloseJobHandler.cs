using PulseForms.Infrastructure;
using MassTransit;
using PulseForms.Domain;
namespace PulseForms.Worker;

public sealed class CloseJobHandler(IPublishEndpoint bus)
{
    public async Task Execute(Job job, SurveyProjection survey, CancellationToken ct)
    {
        if (survey.ClosesAt is not null) await bus.Publish(new CloseSurvey(Guid.NewGuid(), survey.Id, survey.ClosesAt.Value, OperationContext.Current), ct);
        job.Status = "Completed";
    }
}
