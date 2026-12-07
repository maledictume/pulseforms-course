using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace PulseForms.Api;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasIndex(x => x.NormalizedLogin).IsUnique();
        builder.Property(x => x.Login).HasMaxLength(40);
        builder.Property(x => x.NormalizedLogin).HasMaxLength(40);
    }
}
