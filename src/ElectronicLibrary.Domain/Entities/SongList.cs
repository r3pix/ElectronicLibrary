using ElectronicLibrary.Domain.Common;

namespace ElectronicLibrary.Domain.Entities;

// A named selection of scores. A private list is visible only to its owner; a public one to everybody who can browse
// the library, guests included.
public class SongList : BaseEntity<Guid>
{
    public string Name { get; set; } = string.Empty;
    public bool IsPublic { get; set; }

    // The owner's AspNetUsers id.
    public string OwnerId { get; set; } = string.Empty;

    public ICollection<SongListItem> Items { get; set; } = [];
}
