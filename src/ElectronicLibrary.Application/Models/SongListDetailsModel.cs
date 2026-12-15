namespace ElectronicLibrary.Application.Models;

public class SongListDetailsModel
{
    public SongListModel List { get; set; } = new();
    public List<AssetModel> Assets { get; set; } = [];
}
