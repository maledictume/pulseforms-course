using PulseForms.Domain;
namespace PulseForms.Tests;

public sealed class SurveyPolicyTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-24T10:00:00Z");
    private static SurveyDefinition Definition() => new() { Questions = [new Question { Title = "Q", Kind = QuestionKind.ShortText }] };
    [Fact]
    public void Ownership_and_versions_are_enforced()
    {
        var id = Guid.NewGuid(); SurveyPolicy.DemandOwner(id, id); SurveyPolicy.DemandVersion(2, 2);
        Assert.Equal(403, Assert.Throws<DomainException>(() => SurveyPolicy.DemandOwner(id, Guid.NewGuid())).Status);
        Assert.Equal(409, Assert.Throws<DomainException>(() => SurveyPolicy.DemandVersion(2, 1)).Status);
    }
    [Fact]
    public void Existing_answers_freeze_structure_but_allow_presentation()
    {
        var d = Definition(); SurveyPolicy.DemandEdit(SurveyStatus.Published, 1, d, d with { Title = "New" });
        SurveyPolicy.DemandEdit(SurveyStatus.Draft, 0, d, d with { RequireLogin = true });
        Assert.Throws<DomainException>(() => SurveyPolicy.DemandEdit(SurveyStatus.Published, 1, d, d with { RequireLogin = true }));
        Assert.Throws<DomainException>(() => SurveyPolicy.DemandEdit(SurveyStatus.Archived, 0, d, d));
    }
    [Theory]
    [InlineData(SurveyStatus.Draft)]
    [InlineData((SurveyStatus)999)]
    public void Invalid_status_is_rejected(SurveyStatus target) => Assert.Throws<DomainException>(() => SurveyPolicy.DemandTransition(SurveyStatus.Published, target, Definition(), Now));
    [Fact]
    public void Publishing_observes_the_supplied_clock()
    {
        SurveyPolicy.DemandTransition(SurveyStatus.Draft, SurveyStatus.Published, Definition() with { ClosesAt = Now.AddMinutes(1) }, Now);
        SurveyPolicy.DemandTransition(SurveyStatus.Published, SurveyStatus.Paused, Definition(), Now);
        Assert.Throws<DomainException>(() => SurveyPolicy.DemandTransition(SurveyStatus.Archived, SurveyStatus.Published, Definition(), Now));
        Assert.Throws<DomainException>(() => SurveyPolicy.DemandTransition(SurveyStatus.Draft, SurveyStatus.Published, Definition() with { ClosesAt = Now }, Now));
    }
}
