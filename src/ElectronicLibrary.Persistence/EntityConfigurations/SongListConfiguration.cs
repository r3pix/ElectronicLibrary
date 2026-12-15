using ElectronicLibrary.Domain.Entities;
using ElectronicLibrary.Persistence.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicLibrary.Persistence.EntityConfigurations;

public class SongListConfiguration() : BaseEntityConfiguration<Guid, SongList>("SongLists")
{
    public override void Configure(EntityTypeBuilder<SongList> builder)
    {
        base.Configure(builder);

        builder.Property(x => x.Name).HasMaxLength(200);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
    }
}
