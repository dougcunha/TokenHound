using Serilog;
using TokenHound.Infrastructure.Engine;

namespace TokenHound.App.Linux;

/// <summary>
/// Drains startup tasks, async resources, and synchronous disposables on Linux application shutdown.
/// </summary>
internal static class LinuxShutdownCoordinator
{
    public static async Task DrainAsync(
        IReadOnlyList<Task> startupTasks,
        IReadOnlyList<IAsyncDisposable> asyncResources,
        UsageStore? usageStore,
        IReadOnlyList<IDisposable> disposableResources,
        Action<Action> dispatchUi)
    {

        await DrainTasksAsync(startupTasks).ConfigureAwait(false);
        await DisposeAsyncResourcesAsync(asyncResources).ConfigureAwait(false);
        await StopUsageStoreAsync(usageStore).ConfigureAwait(false);
        DisposeSyncResources(disposableResources, dispatchUi);
    }

    private static async Task DrainTasksAsync(IReadOnlyList<Task> tasks)
    {

        foreach (var task in tasks)
        {

            try
            {

                await task.ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {

                Log.Debug(ex, "Startup task faulted during shutdown");
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    private static async Task DisposeAsyncResourcesAsync(IReadOnlyList<IAsyncDisposable> resources)
    {

        foreach (var resource in resources)
        {

            try
            {

                await resource.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {

                Log.Warning(ex, "Failed to dispose async resource");
            }
        }
    }

    private static async Task StopUsageStoreAsync(UsageStore? usageStore)
    {

        if (usageStore is null)
            return;

        try
        {

            await usageStore.StopAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {

            Log.Warning(ex, "Failed to stop UsageStore");
        }

        usageStore.Dispose();
    }

    private static void DisposeSyncResources(
        IReadOnlyList<IDisposable> resources,
        Action<Action> dispatchUi)
    {

        foreach (var resource in resources)
        {

            try
            {

                if (resource is UI.LinuxNotchWindow)
                    dispatchUi(resource.Dispose);
                else
                    resource.Dispose();
            }
            catch (Exception ex)
            {

                Log.Warning(ex, "Failed to dispose resource");
            }
        }
    }
}
