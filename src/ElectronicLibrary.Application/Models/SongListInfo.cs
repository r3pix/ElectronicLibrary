namespace ElectronicLibrary.Application.Models;

// A list as the repository reads it. OwnerId stays on the server; clients get SongListModel.
public record SongListInfo(
    Guid Id,
    string Name,
    bool IsPublic,
    string OwnerId,
    string OwnerName,
    int ItemCount,
    bool ContainsAsset);
