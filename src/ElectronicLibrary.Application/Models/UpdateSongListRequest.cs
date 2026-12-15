namespace ElectronicLibrary.Application.Models;

public class UpdateSongListRequest
{
    public string Name { get; set; } = string.Empty;
    public bool IsPublic { get; set; }
}
