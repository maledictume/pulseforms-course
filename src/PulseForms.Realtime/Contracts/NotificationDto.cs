namespace PulseForms.Realtime;

public sealed record NotificationDto(Guid Id, Guid SurveyId, string Title, string Message, string Kind, int ResponseCount, DateTimeOffset CreatedAt, bool Read, string? TraceParent = null, string? CorrelationId = null);
