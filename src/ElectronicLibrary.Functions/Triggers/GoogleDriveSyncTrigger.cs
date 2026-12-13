using ElectronicLibrary.Application.Interfaces;
using Microsoft.Azure.Functions.Worker;

namespace ElectronicLibrary.Functions.Triggers;

// Indexes the Google Drive sheet music folder (see docs/plans/google-drive-sheet-music-sync.md). The schedule comes
// from the "GoogleDriveSyncSchedule" app setting (NCRONTAB, e.g. "0 */15 * * * *"), which must be set or the host
// cannot index this function. The timer takes a singleton lock in AzureWebJobsStorage, so runs never overlap.
public class GoogleDriveSyncTrigger(IDriveSyncService driveSync)
{
    [Function("GoogleDriveSync")]
    public Task RunAsync(
        [TimerTrigger("%GoogleDriveSyncSchedule%")] TimerInfo timer,
        CancellationToken cancellationToken) =>
        driveSync.SyncAsync(cancellationToken);
}
