using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace PulseForms.Api;

public sealed class SurveyConfiguration : IEntityTypeConfiguration<Survey>
{
    public void Configure(EntityTypeBuilder<Survey> builder)
    {
        builder.HasIndex(x => new { x.OwnerId, x.UpdatedAt });
        builder.HasIndex(x => new { x.Listed, x.Status, x.UpdatedAt });
        builder.Property(x => x.Version).IsConcurrencyToken();
    }
}
