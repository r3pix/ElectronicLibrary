using ElectronicLibrary.Application.Models;

namespace ElectronicLibrary.Application.Interfaces;

public interface IDriveSyncService
{
    Task<DriveSyncResult> SyncAsync(CancellationToken ct = default);
}
