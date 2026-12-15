using ElectronicLibrary.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicLibrary.Persistence.EntityConfigurations;

public class SongListItemConfiguration() : BaseEntityConfiguration<Guid, SongListItem>("SongListItems")
{
    public override void Configure(EntityTypeBuilder<SongListItem> builder)
    {
        base.Configure(builder);

        builder.HasIndex(x => new { x.SongListId, x.AssetId }).IsUnique();
        builder.HasOne(x => x.SongList).WithMany(x => x.Items).HasForeignKey(x => x.SongListId);
        builder.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId);

        // Replaces the base filter. A song whose file is gone from Drive is only hidden: if the sync revives the asset,
        // it is back on its lists.
        builder.HasQueryFilter(x => x.IsActive && x.SongList.IsActive && x.Asset.IsActive);
    }
}
