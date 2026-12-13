using ElectronicLibrary.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicLibrary.Persistence.EntityConfigurations;

public class AssetConfiguration() : BaseEntityConfiguration<Guid, Asset>("Assets")
{
    public override void Configure(EntityTypeBuilder<Asset> builder)
    {
        base.Configure(builder);

        // Nullable since Google Drive assets have no blob. SQL Server only enforces uniqueness on non-null values
        // (EF Core adds the IS NOT NULL filter for nullable unique indexes). Both indexes cover soft-deleted rows.
        builder.Property(x => x.BlobName).HasMaxLength(1024);
        builder.HasIndex(x => x.BlobName).IsUnique();

        builder.Property(x => x.ExternalId).HasMaxLength(128);
        builder.HasIndex(x => x.ExternalId).IsUnique();

        builder.Property(x => x.Title).HasMaxLength(512);
        builder.Property(x => x.ContentType).HasMaxLength(256);
        builder.Property(x => x.UploadedBy).HasMaxLength(256);
        builder.Property(x => x.ThumbnailBlobName).HasMaxLength(1024);
        builder.Property(x => x.PreviewBlobName).HasMaxLength(1024);
        builder.Property(x => x.ExternalUrl).HasMaxLength(2048);
        builder.Property(x => x.ExternalChecksum).HasMaxLength(64);
        builder.Property(x => x.Folder).HasMaxLength(512);
    }
}
