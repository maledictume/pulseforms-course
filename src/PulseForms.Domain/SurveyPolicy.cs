namespace PulseForms.Domain;

public static class SurveyPolicy
{
    public static void DemandOwner(Guid ownerId, Guid actorId)
    {
        if (ownerId != actorId) throw new DomainException("Этот опрос принадлежит другому пользователю.", 403);
    }
    public static void DemandVersion(long current, long expected)
    {
        if (current != expected) throw new DomainException("Опрос изменён в другой вкладке. Обновите страницу.", 409);
    }
    public static void DemandEdit(SurveyStatus status, int responses, SurveyDefinition current, SurveyDefinition next)
    {
        if (status == SurveyStatus.Archived) throw new DomainException("Архивный опрос нельзя изменять.", 409);
        SurveyRules.Validate(next, status == SurveyStatus.Published);
        if (responses > 0 && SurveyRules.Structure(current) != SurveyRules.Structure(next))
            throw new DomainException("После первого ответа нельзя менять вопросы, режим теста или требование входа. Создайте копию опроса.", 409);
    }
    public static void DemandTransition(SurveyStatus current, SurveyStatus next, SurveyDefinition definition, DateTimeOffset now)
    {
        if (!Enum.IsDefined(next) || current == SurveyStatus.Archived || next == SurveyStatus.Draft)
            throw new DomainException("Недопустимый переход состояния.", 409);
        if (next == SurveyStatus.Published)
        {
            SurveyRules.Validate(definition, true);
            if (definition.ClosesAt <= now) throw new DomainException("Сначала установите время закрытия в будущем или уберите его.");
        }
    }
}
