using PulseForms.Domain;

namespace PulseForms.Tests;

public sealed class SurveyRulesTests
{
    private static Question Question(QuestionKind kind = QuestionKind.SingleChoice) => new()
    {
        Id = "q",
        Title = "Вопрос",
        Kind = kind,
        Choices = [new("a", "Первый"), new("b", "Второй")],
        CorrectChoiceIds = kind is QuestionKind.SingleChoice or QuestionKind.MultipleChoice ? ["a"] : []
    };
    private static SurveyDefinition Definition(Question? q = null) => new() { Title = "Тест", Questions = [q ?? Question()], IsQuiz = true };
    private static Answer Answer(List<string>? choices = null, string? text = null, Guid? file = null) => new("q", choices ?? [], text, file);

    [Fact] public void Valid_definition_and_exact_quiz_score() { SurveyRules.Validate(Definition(), true); Assert.Equal(1, SurveyRules.ValidateAnswers(Definition(), [Answer(["a"])])); }
    [Fact] public void Wrong_choice_has_zero_points() => Assert.Equal(0, SurveyRules.ValidateAnswers(Definition(), [Answer(["b"])]));
    [Fact] public void Non_quiz_has_zero_points() => Assert.Equal(0, SurveyRules.ValidateAnswers(Definition() with { IsQuiz = false }, [Answer(["a"])]));
    [Fact] public void Required_answer_cannot_be_omitted() => Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(Definition(), []));
    [Fact] public void Optional_question_can_be_omitted() => Assert.Equal(0, SurveyRules.ValidateAnswers(Definition(Question() with { Required = false }), []));
    [Fact] public void Duplicate_questions_are_rejected() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition() with { Questions = [Question(), Question()] }));
    [Fact] public void Duplicate_answers_are_rejected() => Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(Definition(), [Answer(["a"]), Answer(["a"])]));
    [Fact] public void Unknown_question_is_rejected() => Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(Definition(), [new("unknown", ["a"], null, null)]));
    [Fact] public void Unknown_choice_is_rejected() => Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(Definition(), [Answer(["unknown"])]));
    [Fact] public void Duplicate_choices_are_rejected() => Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(Definition(), [Answer(["a", "a"])]));
    [Fact] public void Single_choice_rejects_multiple() => Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(Definition(), [Answer(["a", "b"])]));
    [Fact] public void Choice_question_rejects_hidden_text() => Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(Definition(), [Answer(["a"], "hidden")]));
    [Fact]
    public void Multiple_choice_requires_exact_set_for_score()
    {
        var d = Definition(Question(QuestionKind.MultipleChoice) with { CorrectChoiceIds = ["a", "b"], MaxSelections = 2 });
        Assert.Equal(0, SurveyRules.ValidateAnswers(d, [Answer(["a"])])); Assert.Equal(1, SurveyRules.ValidateAnswers(d, [Answer(["b", "a"])]));
    }
    [Fact] public void Multiple_choice_obeys_limits() => Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(Definition(Question(QuestionKind.MultipleChoice) with { MaxSelections = 1 }), [Answer(["a", "b"])]));
    [Theory]
    [InlineData(QuestionKind.ShortText)]
    [InlineData(QuestionKind.LongText)]
    public void Text_answer_is_validated(QuestionKind kind)
    {
        var d = Definition(Question(kind) with { MaxLength = 3 });
        Assert.Equal(0, SurveyRules.ValidateAnswers(d, [Answer(text: "abc")]));
        Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(d, [Answer(text: "abcd")]));
        Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(d, [Answer(["a"], "abc")]));
    }
    [Theory]
    [InlineData("1", true)]
    [InlineData("5", true)]
    [InlineData("0", false)]
    [InlineData("6", false)]
    [InlineData("NaN", false)]
    public void Rating_range(string text, bool valid)
    {
        var d = Definition(Question(QuestionKind.Rating));
        if (valid) Assert.Equal(0, SurveyRules.ValidateAnswers(d, [Answer(text: text)]));
        else Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(d, [Answer(text: text)]));
    }
    [Theory]
    [InlineData("2026-10-23", true)]
    [InlineData("2026-02-30", false)]
    [InlineData("yesterday", false)]
    public void Date_validation(string text, bool valid)
    {
        var d = Definition(Question(QuestionKind.Date));
        if (valid) Assert.Equal(0, SurveyRules.ValidateAnswers(d, [Answer(text: text)]));
        else Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(d, [Answer(text: text)]));
    }
    [Fact]
    public void File_answer_needs_file_id()
    {
        var d = Definition(Question(QuestionKind.File));
        Assert.Equal(0, SurveyRules.ValidateAnswers(d, [Answer(file: Guid.NewGuid())]));
        Assert.Throws<DomainException>(() => SurveyRules.ValidateAnswers(d, [Answer(text: "path")]));
    }
    [Fact]
    public void Deadline_is_exclusive_and_cannot_be_bypassed()
    {
        var now = DateTimeOffset.UtcNow; var d = Definition() with { ClosesAt = now };
        Assert.False(SurveyRules.IsOpen(SurveyStatus.Published, d, now));
        Assert.True(SurveyRules.IsOpen(SurveyStatus.Published, d, now.AddTicks(-1)));
        Assert.False(SurveyRules.IsOpen(SurveyStatus.Closed, Definition(), now));
        Assert.False(SurveyRules.IsOpen(SurveyStatus.Paused, Definition(), now));
    }
    [Theory]
    [InlineData(ResultVisibility.OwnerOnly, false, true, true, false)]
    [InlineData(ResultVisibility.OwnerOnly, true, false, false, true)]
    [InlineData(ResultVisibility.Public, false, false, false, true)]
    [InlineData(ResultVisibility.AfterSubmission, false, true, false, true)]
    [InlineData(ResultVisibility.AfterSubmission, false, false, true, false)]
    [InlineData(ResultVisibility.AfterClose, false, false, false, false)]
    [InlineData(ResultVisibility.AfterClose, false, false, true, true)]
    public void Results_visibility(ResultVisibility v, bool owner, bool submitted, bool closed, bool expected) => Assert.Equal(expected, SurveyRules.CanViewResults(v, owner, submitted, closed));
    [Fact] public void Public_question_never_contains_answer_key() => Assert.Empty(Question().PublicView().CorrectChoiceIds);
    [Fact] public void Hundred_questions_limit() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition() with { Questions = Enumerable.Range(0, 101).Select(i => Question() with { Id = i.ToString() }).ToList() }));
    [Fact] public void Draft_may_be_empty_but_cannot_publish() { var d = Definition() with { Questions = [] }; SurveyRules.Validate(d); Assert.Throws<DomainException>(() => SurveyRules.Validate(d, true)); }
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Title_is_required(string title) => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition() with { Title = title }));
    [Fact] public void Title_length_is_limited() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition() with { Title = new string('x', 201) }));
    [Fact] public void Report_interval_is_whitelisted() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition() with { ReportMinutes = 1 }));
    [Fact] public void Css_injection_is_rejected() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition() with { Color = "url(https://example.invalid)" }));
    [Fact] public void Empty_choices_are_rejected() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition(Question() with { Choices = [] })));
    [Fact] public void Invalid_correct_choice_is_rejected() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition(Question() with { CorrectChoiceIds = ["unknown"] })));
    [Fact] public void Incorrect_limits_are_rejected() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition(Question() with { MaxSelections = 0 })));
    [Fact] public void Invalid_rating_scale_is_rejected() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition(Question() with { RatingMax = 11 })));
    [Fact] public void Text_cannot_have_automatic_answer_key() => Assert.Throws<DomainException>(() => SurveyRules.Validate(Definition(Question(QuestionKind.ShortText) with { CorrectChoiceIds = ["a"] })));
    [Fact] public void Structure_changes_exclude_presentation_settings() { var d = Definition(); Assert.Equal(SurveyRules.Structure(d), SurveyRules.Structure(d with { Title = "Другое название", NotifyOnVote = false })); Assert.NotEqual(SurveyRules.Structure(d), SurveyRules.Structure(d with { RequireLogin = true })); }
}
