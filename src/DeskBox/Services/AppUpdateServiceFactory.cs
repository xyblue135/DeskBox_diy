namespace DeskBox.Services;

public static class AppUpdateServiceFactory
{
    // Fork build: the Microsoft Store update channel is removed. Every
    // distribution uses the GitHub release updater bound to the fork.
    public static IAppUpdateService Create(AppDistributionService distribution)
        => Create(distribution, static () => true);

    internal static IAppUpdateService Create(AppDistributionService distribution, Func<bool> autoSwitch)
    {
        _ = distribution;
        return new AppUpdateService { AutoSwitchDownloadRoute = autoSwitch };
    }
}
