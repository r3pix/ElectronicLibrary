namespace ElectronicLibrary.Application.Models;

public class CreateSongListRequest
{
    public string Name { get; set; } = string.Empty;
    public bool IsPublic { get; set; }

    // A score to put on the new list straight away.
    public Guid? AssetId { get; set; }
}
