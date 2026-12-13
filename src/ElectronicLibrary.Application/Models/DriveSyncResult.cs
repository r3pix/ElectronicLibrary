namespace ElectronicLibrary.Application.Models;

public record DriveSyncResult(int Added, int Updated, int Removed, int Thumbnails, int PendingThumbnails)
{
    public static readonly DriveSyncResult Skipped = new(0, 0, 0, 0, 0);
}
