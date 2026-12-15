using ElectronicLibrary.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicLibrary.Persistence.EntityConfigurations;

public class SongListItemConfiguration : IEntityTypeConfiguration<SongListItem>
{
    public void Configure(EntityTypeBuilder<SongListItem> builder)
    {
        builder.ToTable("SongListItems");
        builder.HasKey(x => new { x.SongListId, x.AssetId });
        builder.HasOne(x => x.SongList).WithMany(x => x.Items).HasForeignKey(x => x.SongListId);
        builder.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId);

        // A song whose file is gone from Drive is only hidden: if the sync revives the asset, it is back on its lists.
        builder.HasQueryFilter(x => x.SongList.IsActive && x.Asset.IsActive);
    }
}
