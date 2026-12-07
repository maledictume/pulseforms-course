using PulseForms.Infrastructure;
using MassTransit;
using PulseForms.Domain;
namespace PulseForms.Worker;

public sealed class ReportJobHandler(IPublishEndpoint bus, TimeProvider clock)
{
    public async Task Execute(Job job, SurveyProjection survey, CancellationToken ct)
    {
        if (survey.ReportMinutes <= 0) { job.Status = "Cancelled"; return; }
        await bus.Publish(new NotificationReady(Guid.NewGuid(), survey.OwnerId, survey.Id, survey.Title,
            $"Периодический отчёт: собрано {survey.ResponseCount} ответов.", "report", survey.ResponseCount, clock.GetUtcNow(), OperationContext.Current), ct);
        job.DueAt = clock.GetUtcNow().AddMinutes(survey.ReportMinutes); job.Status = "Pending"; job.Attempts = 0;
    }
}
