using System.Text.Json;
namespace PulseForms.Domain;

public sealed record SurveyDefinition
{
    public string Title { get; init; } = "Новый опрос";
    public string Description { get; init; } = "";
    public List<Question> Questions { get; init; } = [];
    public bool RequireLogin { get; init; }
    public bool Listed { get; init; }
    public bool IsQuiz { get; init; }
    public ResultVisibility Results { get; init; }
    public DateTimeOffset? ClosesAt { get; init; }
    public bool NotifyOnVote { get; init; } = true;
    public int ReportMinutes { get; init; } = 60;
    public string ThankYou { get; init; } = "Спасибо! Ваш ответ сохранён.";
    public string Color { get; init; } = "#28594f";
}
