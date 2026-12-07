using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
namespace PulseForms.Api;

public sealed class ResultsService(ApiDb db, SurveyStore surveys, ResultsStore results, ResponseService responses)
{
    public async Task<SurveyResults> Get(Guid id, Guid? actor, string? key, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 10000); pageSize = Math.Clamp(pageSize, 1, 100);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var s = await surveys.Find(id, ct); var owner = actor == s.OwnerId;
        if (!owner && s.Status is SurveyStatus.Draft or SurveyStatus.Archived) throw new DomainException("Опрос недоступен.", 404);
        var submitted = key is not null && await db.Submissions.AnyAsync(x => x.SurveyId == id && x.VoterKey == key, ct);
        if (!SurveyRules.CanViewResults(s.Definition.Results, owner, submitted, responses.EffectiveStatus(s) == SurveyStatus.Closed)) throw new DomainException("Автор ограничил доступ к результатам.", 403);
        var counts = (await results.Counts(id, ct)).ToDictionary(x => x.QuestionId);
        var choices = (await results.Choices(id, ct)).ToLookup(x => x.QuestionId);
        var texts = (await results.Texts(id, (page - 1) * pageSize, pageSize, ct)).ToLookup(x => x.QuestionId);
        var files = (owner ? await results.Files(id, (page - 1) * pageSize, pageSize, ct) : []).ToLookup(x => x.QuestionId);
        var average = s.Definition.IsQuiz ? await db.Submissions.Where(x => x.SurveyId == id).AverageAsync(x => (double?)x.Score, ct) : null;
        var questions = s.Definition.Questions.Select(q => new QuestionResult(q.Id, q.Title, q.Kind, counts.GetValueOrDefault(q.Id)?.Count ?? 0,
            q.Choices.Select(c => new ChoiceResult(c.Id, c.Text, choices[q.Id].FirstOrDefault(x => x.Value == c.Id)?.Count ?? 0)).ToList(),
            texts[q.Id].Select(x => (string?)x.Value).ToList(), q.Kind == QuestionKind.Rating ? counts.GetValueOrDefault(q.Id)?.Average : null,
            files[q.Id].Select(x => new FileResult(x.Id, x.Name)).ToList(), q.Kind is QuestionKind.ShortText or QuestionKind.LongText or QuestionKind.Date or QuestionKind.Rating ? counts.GetValueOrDefault(q.Id)?.Count ?? 0 : 0, owner && q.Kind == QuestionKind.File ? counts.GetValueOrDefault(q.Id)?.Count ?? 0 : 0)).ToList();
        await tx.CommitAsync(ct); return new(s.Id, s.Title, s.ResponseCount, average, questions, page, pageSize);
    }
    public Task<Survey> AuthorizeExport(Guid id, Guid actor, CancellationToken ct) => surveys.Owned(id, actor, ct);
    public async IAsyncEnumerable<string> Export(Survey survey, [EnumeratorCancellation] CancellationToken ct)
    {
        yield return "Вопрос;Вариант;Количество";
        var choices = await results.Choices(survey.Id, ct);
        foreach (var q in survey.Definition.Questions.Where(q => q.Kind is QuestionKind.SingleChoice or QuestionKind.MultipleChoice))
            foreach (var choice in q.Choices)
                yield return $"{Cell(q.Title)};{Cell(choice.Text)};{choices.FirstOrDefault(x => x.QuestionId == q.Id && x.Value == choice.Id)?.Count ?? 0}";
        var questions = survey.Definition.Questions.ToDictionary(q => q.Id);
        await foreach (var row in results.ExportTexts(survey.Id).WithCancellation(ct))
            if (questions.TryGetValue(row.QuestionId, out var q) && q.Kind is not (QuestionKind.File or QuestionKind.SingleChoice or QuestionKind.MultipleChoice))
                yield return $"{Cell(q.Title)};{Cell(row.Value)};{row.Count}";
    }
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
