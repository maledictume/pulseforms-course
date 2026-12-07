using System.Text.Json;
using System.Text.Json.Serialization;

namespace PulseForms.Domain;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum QuestionKind { SingleChoice, MultipleChoice, ShortText, LongText, Rating, Date, File }
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SurveyStatus { Draft, Published, Paused, Closed, Archived }
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ResultVisibility { OwnerOnly, AfterSubmission, Public, AfterClose }

public sealed record Choice(string Id, string Text);

public sealed record Answer(string QuestionId, List<string> ChoiceIds, string? Text, Guid? FileId);
