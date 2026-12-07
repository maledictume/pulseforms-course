using System.Text.Json;
namespace PulseForms.Domain;

public static class SurveyRules
{
    public static void Validate(SurveyDefinition definition, bool publishing = false)
    {
        if (definition is null || definition.Title is null || definition.Description is null || definition.ThankYou is null || definition.Color is null
            || definition.Questions is null || definition.Questions.Any(q => q is null || q.Description is null || q.Choices is null || q.CorrectChoiceIds is null))
            throw new DomainException("Поля опроса и список вопросов не могут быть null.");
        if (!Enum.IsDefined(definition.Results)) throw new DomainException("Неизвестная настройка результатов.");
        if (string.IsNullOrWhiteSpace(definition.Title) || definition.Title.Length > 200)
            throw new DomainException("Название должно содержать от 1 до 200 символов.");
        if (definition.Description.Length > 5000 || definition.ThankYou.Length > 1000)
            throw new DomainException("Слишком длинное описание или сообщение завершения.");
        if (definition.Questions.Count > 100 || (publishing && definition.Questions.Count == 0))
            throw new DomainException("В опубликованном опросе должно быть от 1 до 100 вопросов.");
        if (definition.ReportMinutes is not (0 or 5 or 15 or 60 or 1440 or 10080))
            throw new DomainException("Выберите допустимую частоту отчёта.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(definition.Color, "^#[0-9a-fA-F]{6}$"))
            throw new DomainException("Некорректный цвет.");
        if (definition.Questions.Select(x => x.Id).Distinct().Count() != definition.Questions.Count)
            throw new DomainException("Идентификаторы вопросов должны быть уникальны.");
        foreach (var q in definition.Questions)
        {
            if (string.IsNullOrWhiteSpace(q.Id) || q.Id.Length > 64 || string.IsNullOrWhiteSpace(q.Title) || q.Title.Length > 500 || q.Description.Length > 2000)
                throw new DomainException("Укажите вопрос длиной до 500 символов.");
            if (!Enum.IsDefined(q.Kind) || !Enum.IsDefined(definition.Results))
                throw new DomainException("Неизвестный тип вопроса или настройка результатов.");
            if (q.MaxLength is < 1 or > 10000 || q.RatingMax is < 2 or > 10 || q.Points is < 0 or > 100)
                throw new DomainException("Некорректные ограничения вопроса.");
            if (q.Kind is QuestionKind.SingleChoice or QuestionKind.MultipleChoice)
            {
                if (q.Choices.Count is < 2 or > 50 || q.Choices.Any(c => c is null || string.IsNullOrWhiteSpace(c.Id) || c.Id.Length > 64 || string.IsNullOrWhiteSpace(c.Text) || c.Text.Length > 300)
                    || q.Choices.Select(c => c.Id).Distinct().Count() != q.Choices.Count)
                    throw new DomainException("Добавьте от 2 до 50 непустых вариантов с уникальными идентификаторами.");
                if (q.MinSelections < 0 || q.MaxSelections < Math.Max(1, q.MinSelections) || q.MaxSelections > 50)
                    throw new DomainException("Некорректное ограничение выбора.");
                if (q.CorrectChoiceIds.Except(q.Choices.Select(c => c.Id)).Any() || q.CorrectChoiceIds.Distinct().Count() != q.CorrectChoiceIds.Count
                    || (q.Kind == QuestionKind.SingleChoice && q.CorrectChoiceIds.Count > 1))
                    throw new DomainException("Проверьте правильные ответы.");
            }
            else if (q.CorrectChoiceIds.Count > 0)
                throw new DomainException("Автоматическая проверка доступна для вопросов с выбором.");
        }
    }

    public static int ValidateAnswers(SurveyDefinition definition, IReadOnlyList<Answer> answers)
    {
        if (answers is null || answers.Any(a => a is null || a.QuestionId is null || a.ChoiceIds is null))
            throw new DomainException("Некорректный формат ответов.");
        if (answers.Count > 100 || answers.Select(x => x.QuestionId).Distinct().Count() != answers.Count
            || answers.Any(a => definition.Questions.All(q => q.Id != a.QuestionId)))
            throw new DomainException("Некорректный набор ответов.");
        var score = 0;
        foreach (var q in definition.Questions)
        {
            var a = answers.SingleOrDefault(a => a.QuestionId == q.Id);
            var empty = a is null || (a.ChoiceIds.Count == 0 && string.IsNullOrWhiteSpace(a.Text) && a.FileId is null);
            if (empty)
            {
                if (q.Required) throw new DomainException($"Ответьте на вопрос «{q.Title}».");
                continue;
            }
            if (a!.ChoiceIds.Distinct().Count() != a.ChoiceIds.Count)
                throw new DomainException("Варианты ответа не должны повторяться.");
            switch (q.Kind)
            {
                case QuestionKind.SingleChoice:
                case QuestionKind.MultipleChoice:
                    if (a.Text is not null || a.FileId is not null || a.ChoiceIds.Except(q.Choices.Select(x => x.Id)).Any()
                        || (q.Kind == QuestionKind.SingleChoice && a.ChoiceIds.Count != 1)
                        || (q.Kind == QuestionKind.MultipleChoice && (a.ChoiceIds.Count < q.MinSelections || a.ChoiceIds.Count > q.MaxSelections)))
                        throw new DomainException($"Проверьте выбранные варианты в вопросе «{q.Title}».");
                    if (definition.IsQuiz && q.CorrectChoiceIds.Count > 0 && a.ChoiceIds.ToHashSet().SetEquals(q.CorrectChoiceIds)) score += q.Points;
                    break;
                case QuestionKind.ShortText:
                case QuestionKind.LongText:
                    if (a.Text is null || a.Text.Length > q.MaxLength || a.ChoiceIds.Count > 0 || a.FileId is not null)
                        throw new DomainException($"Проверьте текст в вопросе «{q.Title}».");
                    break;
                case QuestionKind.Rating:
                    if (!int.TryParse(a.Text, out var rating) || rating < 1 || rating > q.RatingMax || a.ChoiceIds.Count > 0 || a.FileId is not null)
                        throw new DomainException("Некорректная оценка.");
                    break;
                case QuestionKind.Date:
                    if (!DateOnly.TryParseExact(a.Text, "yyyy-MM-dd", out _) || a.ChoiceIds.Count > 0 || a.FileId is not null)
                        throw new DomainException("Некорректная дата.");
                    break;
                case QuestionKind.File:
                    if (a.FileId is null || a.Text is not null || a.ChoiceIds.Count > 0) throw new DomainException("Прикрепите файл.");
                    break;
                default: throw new DomainException("Неизвестный тип вопроса.");
            }
        }
        return score;
    }

    public static bool IsOpen(SurveyStatus status, SurveyDefinition definition, DateTimeOffset now) =>
        status == SurveyStatus.Published && (definition.ClosesAt is null || definition.ClosesAt > now);

    public static bool CanViewResults(ResultVisibility visibility, bool owner, bool submitted, bool closed) =>
        owner || visibility == ResultVisibility.Public || (visibility == ResultVisibility.AfterSubmission && submitted)
        || (visibility == ResultVisibility.AfterClose && closed);

    public static string Structure(SurveyDefinition definition) => JsonSerializer.Serialize(new { definition.Questions, definition.IsQuiz, definition.RequireLogin });
}
