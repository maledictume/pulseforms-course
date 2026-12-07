using MassTransit;
using PulseForms.Domain;
namespace PulseForms.Api;

public sealed class CloseSurveyConsumer(SurveyService surveys) : IConsumer<CloseSurvey>
{
    public Task Consume(ConsumeContext<CloseSurvey> context) => surveys.CloseAtDeadline(context.Message.SurveyId, context.Message.Deadline, context.CancellationToken);
}
