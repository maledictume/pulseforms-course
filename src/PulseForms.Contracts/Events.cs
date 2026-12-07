namespace PulseForms.Domain;

// Integration events contain only aggregate counts; no respondent identity or answers.
public sealed record SurveyChanged(Guid EventId, Guid SurveyId, Guid OwnerId, string Title,
    int ResponseCount, long Version, SurveyStatus Status, bool NotifyOnVote, int ReportMinutes,
    DateTimeOffset? ClosesAt, bool IsVote, DateTimeOffset OccurredAt, string? OperationId = null) : ICorrelatedOperation;
public sealed record CloseSurvey(Guid EventId, Guid SurveyId, DateTimeOffset Deadline, string? OperationId = null) : ICorrelatedOperation;
public sealed record NotificationReady(Guid EventId, Guid UserId, Guid SurveyId, string Title,
    string Message, string Kind, int ResponseCount, DateTimeOffset CreatedAt, string? OperationId = null) : ICorrelatedOperation;

public interface ICorrelatedOperation { string? OperationId { get; } }
