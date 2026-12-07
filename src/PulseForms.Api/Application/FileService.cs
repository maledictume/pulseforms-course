using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
namespace PulseForms.Api;

public sealed class FileService(ApiDb db, SurveyStore store, ResponseService responses, TimeProvider clock, IConfiguration config)
{
    public async Task<FileReceipt> Upload(Guid id, string questionId, string key, bool authenticated, string name, byte[] content, CancellationToken ct)
    {
        if (!config.GetValue("Features:FileUploads", true)) throw new DomainException("Загрузка файлов отключена.", 403);
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (content.Length is <= 0 or > 5 * 1024 * 1024 || !new[] { ".pdf", ".txt", ".png", ".jpg", ".jpeg", ".csv", ".docx", ".xlsx" }.Contains(extension))
            throw new DomainException("Допустим файл до 5 МБ: PDF, TXT, PNG, JPG, CSV, DOCX, XLSX.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await store.Lock(id, ct); responses.DemandOpen(s, authenticated);
        if (!s.Definition.Questions.Any(q => q.Id == questionId && q.Kind == QuestionKind.File)) throw new DomainException("Вопрос для файла не найден.");
        if (await db.Submissions.AnyAsync(x => x.SurveyId == id && x.VoterKey == key, ct)) throw new DomainException("Вы уже ответили.", 409);
        await db.Uploads.Where(f => f.SurveyId == id && f.QuestionId == questionId && f.VoterKey == key && !f.Committed).ExecuteDeleteAsync(ct);
        var safeName = Path.GetFileName(name); safeName = safeName[..Math.Min(safeName.Length, 180)];
        var upload = new Upload { SurveyId = id, QuestionId = questionId, VoterKey = key, Name = safeName, Content = content, CreatedAt = clock.GetUtcNow() };
        db.Uploads.Add(upload); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(upload.Id, upload.Name);
    }
    public async Task<FileDownload> Download(Guid id, Guid fileId, Guid actor, CancellationToken ct)
    {
        await store.Owned(id, actor, ct);
        return await db.Uploads.AsNoTracking().Where(f => f.Id == fileId && f.SurveyId == id && f.Committed).Select(f => new FileDownload(f.Content, f.Name)).SingleOrDefaultAsync(ct)
            ?? throw new DomainException("Файл не найден.", 404);
    }
}
