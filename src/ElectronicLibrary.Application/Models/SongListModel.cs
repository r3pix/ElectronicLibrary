namespace ElectronicLibrary.Application.Models;

public class SongListModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsPublic { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public int ItemCount { get; set; }

    // Relative to the user who asks.
    public bool IsMine { get; set; }
    public bool CanManage { get; set; }

    // Whether the asset given in GetSongListsQuery.AssetId is on this list; false when none was given.
    public bool ContainsAsset { get; set; }
}
