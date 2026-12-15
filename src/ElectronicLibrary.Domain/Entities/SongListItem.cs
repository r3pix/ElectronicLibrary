using ElectronicLibrary.Domain.Common;

namespace ElectronicLibrary.Domain.Entities;

// Taking a song off a list deletes the row: it carries nothing worth keeping.
public class SongListItem : BaseEntity<Guid>
{
    public Guid SongListId { get; set; }
    public SongList SongList { get; set; } = null!;

    public Guid AssetId { get; set; }
    public Asset Asset { get; set; } = null!;
    public int Order { get; set; }

    public DateTime AddedAt { get; set; }
}
