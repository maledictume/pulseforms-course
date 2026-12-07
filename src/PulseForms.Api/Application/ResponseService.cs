using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Api;

public sealed class ResponseService(ApiDb db, SurveyStore store, SurveyWriter writer, TimeProvider clock)
{
    public async Task<PublicSurvey> Get(Guid id, string key, CancellationToken ct)
    {
        var s = await store.Public(id, ct); var d = s.Definition;
        return new(s.Id, s.Title, EffectiveStatus(s), d with { Questions = d.Questions.Select(q => q.PublicView()).ToList() },
            SurveyRules.IsOpen(s.Status, d, clock.GetUtcNow()), await db.Submissions.AnyAsync(x => x.SurveyId == id && x.VoterKey == key, ct));
    }
    public SurveyStatus EffectiveStatus(Survey s) => s.Status == SurveyStatus.Published && s.Definition.ClosesAt <= clock.GetUtcNow() ? SurveyStatus.Closed : s.Status;
    public void DemandOpen(Survey s, bool authenticated)
    {
        if (!SurveyRules.IsOpen(s.Status, s.Definition, clock.GetUtcNow())) throw new DomainException("Приём ответов закрыт.", 409);
        if (s.Definition.RequireLogin && !authenticated) throw new DomainException("Для прохождения войдите в аккаунт.", 401);
    }
    public async Task<ResponseReceipt> Submit(Guid id, SubmitAnswers input, string key, bool authenticated, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await store.Lock(id, ct); DemandOpen(s, authenticated);
        if (await db.Submissions.AnyAsync(x => x.SurveyId == id && x.VoterKey == key, ct)) throw new DomainException("Вы уже отправили ответ на этот опрос.", 409);
        var score = SurveyRules.ValidateAnswers(s.Definition, input.Answers);
        var fileAnswers = input.Answers.Where(a => a.FileId is not null).ToList();
        var ids = fileAnswers.Select(a => a.FileId!.Value).ToList();
        var files = await db.Uploads.Where(f => ids.Contains(f.Id) && f.SurveyId == id && f.VoterKey == key && !f.Committed).ToListAsync(ct);
        foreach (var a in fileAnswers)
        {
            var f = files.SingleOrDefault(f => f.Id == a.FileId && f.QuestionId == a.QuestionId) ?? throw new DomainException("Файл не найден или принадлежит другому участнику.");
            f.Committed = true;
        }
        var response = new Submission { SurveyId = id, VoterKey = key, Score = score, AnswersJson = JsonSerializer.Serialize(input.Answers), CreatedAt = clock.GetUtcNow() };
        db.Submissions.Add(response); s.ResponseCount++; await writer.Save(s, ct, true); await tx.CommitAsync(ct); Telemetry.Votes.Add(1);
        return new(response.Id, s.Definition.ThankYou, s.Definition.IsQuiz ? score : null,
            s.Definition.IsQuiz ? s.Definition.Questions.Where(q => q.CorrectChoiceIds.Count > 0).Sum(q => q.Points) : null);
    }
}
