using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace PulseForms.Worker;

public sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.HasIndex(j => new { j.Status, j.DueAt, j.LeaseUntil });
        builder.HasIndex(j => new { j.SurveyId, j.Kind }).IsUnique();
    }
}
