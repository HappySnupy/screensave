namespace ScreenSave.Services;

public class StartupService(SessionService sessionService, DialogService dialogService)
{
    public async Task OfferRecentSessionRestoreAsync(int delayMilliseconds, CancellationToken cancellationToken = default)
    {
        var session = await sessionService.GetMostRecentAsync(cancellationToken);
        if (session is null || session.Files.Count == 0) return;
        var choice = dialogService.AskAboutRecentSession(session.Name ?? "Unnamed session");
        if (choice != RecentSessionChoice.RestoreNow) return;
        var result = await sessionService.RestoreAsync(session, delayMilliseconds, cancellationToken);
        dialogService.ShowInformation(result.Summary, "Recent session restore");
    }
}
