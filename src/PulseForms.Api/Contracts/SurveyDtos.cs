using PulseForms.Domain;
namespace PulseForms.Api;

public sealed record UpdateSurvey(SurveyDefinition Definition, long Version);
public sealed record ChangeStatus(SurveyStatus Status, long Version);
public sealed record SubmitAnswers(List<Answer> Answers);
public sealed record SurveySummary(Guid Id, string Title, SurveyStatus Status, int ResponseCount, DateTimeOffset UpdatedAt, long Version, bool Listed);
public sealed record SurveyDetail(Guid Id, Guid OwnerId, string Title, SurveyStatus Status, int ResponseCount, long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, SurveyDefinition Definition)
{
    public static SurveyDetail From(Survey s) => new(s.Id, s.OwnerId, s.Title, s.Status, s.ResponseCount, s.Version, s.CreatedAt, s.UpdatedAt, s.Definition);
}
public sealed record PublicSurvey(Guid Id, string Title, SurveyStatus Status, SurveyDefinition Definition, bool IsOpen, bool AlreadySubmitted);
public sealed record ResponseReceipt(Guid ReceiptId, string Message, int? Score, int? MaxScore);
public sealed record FileReceipt(Guid Id, string Name);
public sealed record FileDownload(byte[] Content, string Name);
public sealed record CatalogItem(Guid Id, string Title, int ResponseCount, DateTimeOffset UpdatedAt);
public sealed record CatalogPage(int Page, int Total, List<CatalogItem> Items);
public sealed record AdminOverview(int Users, int Surveys, int Responses, int Published);
public sealed record AdminSurvey(Guid Id, string Title, SurveyStatus Status, int ResponseCount, DateTimeOffset UpdatedAt, long Version);
public sealed record ChoiceResult(string Id, string Text, int Count);
public sealed record FileResult(Guid Id, string Name);
public sealed record QuestionResult(string Id, string Title, QuestionKind Kind, int Answered, List<ChoiceResult> Choices, List<string?> Texts, double? RatingAverage, List<FileResult> Files, int TextsTotal = 0, int FilesTotal = 0);
public sealed record SurveyResults(Guid SurveyId, string Title, int TotalResponses, double? AverageScore, List<QuestionResult> Questions, int Page = 1, int PageSize = 100);
