using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace PulseForms.Worker;

public sealed class SurveyProjectionConfiguration : IEntityTypeConfiguration<SurveyProjection>
{
    public void Configure(EntityTypeBuilder<SurveyProjection> builder)
    {

    }
}
