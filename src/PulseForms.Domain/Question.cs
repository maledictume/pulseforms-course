using System.Text.Json;
namespace PulseForms.Domain;

public sealed record Question
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public QuestionKind Kind { get; init; }
    public bool Required { get; init; } = true;
    public List<Choice> Choices { get; init; } = [];
    public int MinSelections { get; init; } = 1;
    public int MaxSelections { get; init; } = 10;
    public int MaxLength { get; init; } = 2000;
    public int RatingMax { get; init; } = 5;
    public List<string> CorrectChoiceIds { get; init; } = [];
    public int Points { get; init; } = 1;
    public Question PublicView() => this with { CorrectChoiceIds = [] };
}
