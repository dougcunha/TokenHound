using Serilog;
using TokenHound.Core.Policies;
using TokenHound.Infrastructure.Configuration;
using TokenHound.Infrastructure.Engine;
using TokenHound.Infrastructure.Providers.Antigravity;
using TokenHound.Infrastructure.Providers.Claude;
using TokenHound.Infrastructure.Providers.Cline;
using TokenHound.Infrastructure.Providers.Codex;
using TokenHound.Infrastructure.Providers.Copilot;
using TokenHound.Infrastructure.Providers.Cursor;
using TokenHound.Infrastructure.Providers.OpenCode;

namespace TokenHound.App.Linux;

/// <summary>
/// Registers all supported LLM usage providers and activity monitors on Linux.
/// </summary>
internal static class LinuxProviderRegistrar
{
    public static void RegisterAll(
        UsageStore usageStore,
        UsageArchive archive,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        Log.Information("Registering provider adapters and activity monitors...");

        RegisterClaude(usageStore, rateLimitPolicy);
        RegisterAntigravity(usageStore, rateLimitPolicy, disposableResources);
        RegisterCodex(usageStore, disposableResources);
        RegisterCursor(usageStore, rateLimitPolicy, disposableResources);
        RegisterCopilot(
            usageStore,
            archive,
            rateLimitPolicy,
            disposableResources
        );
        RegisterOpenCode(usageStore, rateLimitPolicy, disposableResources);
        RegisterCline(usageStore, rateLimitPolicy, disposableResources);
    }

    public static void ApplyEnablement(
        UsageStore usageStore,
        ProviderSettingsStore providerSettingsStore)
    {

        var settings = providerSettingsStore.Load();

        Log.Information("Resolving provider enablement from {SettingsFilePath}", providerSettingsStore.FilePath);

        foreach (var providerId in usageStore.RegisteredProviderIds)
        {

            var isEnabled = settings.IsEnabled(providerId);
            usageStore.SetProviderEnabled(providerId, isEnabled);

            Log.Information(
                "Provider enablement resolved: {ProviderId} monitored {IsEnabled}",
                providerId,
                isEnabled
            );
        }
    }

    private static void RegisterClaude(UsageStore usageStore, RateLimitPolicy rateLimitPolicy)
    {

        var discovery = new ClaudeProfileDiscovery();
        var profiles = discovery.DiscoverProfiles(onlyActive: true);

        if (profiles.Count == 0)
        {

            usageStore.RegisterProvider(new ClaudeOAuthProvider(rateLimitPolicy: rateLimitPolicy));
            usageStore.RegisterActivityMonitor(new ClaudeSessionMonitor());

            return;
        }

        foreach (var profile in profiles)
        {

            var credsPath = Path.Combine(profile.DirectoryPath, ".credentials.json");
            var sessionsDir = Path.Combine(profile.DirectoryPath, "sessions");

            var provider = new ClaudeOAuthProvider(
                discovery: discovery,
                rateLimitPolicy: new RateLimitPolicy(),
                providerId: profile.ProviderId,
                credentialsFilePath: credsPath
            );
            var monitor = new ClaudeSessionMonitor(
                providerId: profile.ProviderId,
                sessionsDirectory: sessionsDir
            );

            usageStore.RegisterProvider(provider);
            usageStore.RegisterActivityMonitor(monitor);
        }
    }

    private static void RegisterAntigravity(
        UsageStore usageStore,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var provider = new AntigravityUsageProvider(rateLimitPolicy: rateLimitPolicy);
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new AntigravityActivityMonitor());
        disposableResources.Add(provider);
    }

    private static void RegisterCodex(UsageStore usageStore, List<IDisposable> disposableResources)
    {

        var provider = new CodexUsageProvider();
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new CodexActivityMonitor());
        disposableResources.Add(provider);
    }

    private static void RegisterCursor(
        UsageStore usageStore,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var provider = new CursorUsageProvider(rateLimitPolicy: rateLimitPolicy);
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new CursorActivityMonitor());
        disposableResources.Add(provider);
    }

    private static void RegisterCopilot(
        UsageStore usageStore,
        UsageArchive archive,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var gate = new CopilotRequestGate(archive, rateLimitPolicy: rateLimitPolicy);
        var billingClient = new CopilotBillingClient(gate: gate);
        var billingService = new CopilotBillingService(
            billingClient,
            new CopilotBillingContextResolver(billingClient),
            archive,
            gate
        );
        var provider = new CopilotUsageProvider(
            null,
            null,
            gate,
            billingService
        );
        var monitor = new CopilotActivityMonitor();

        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(monitor);
        disposableResources.Add(provider);
        disposableResources.Add(billingService);
        disposableResources.Add(billingClient);
        disposableResources.Add(gate);
        disposableResources.Add(monitor);
    }

    private static void RegisterOpenCode(
        UsageStore usageStore,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var provider = new OpenCodeUsageProvider(rateLimitPolicy: rateLimitPolicy);
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new OpenCodeActivityMonitor());
        disposableResources.Add(provider);
    }

    private static void RegisterCline(
        UsageStore usageStore,
        RateLimitPolicy rateLimitPolicy,
        List<IDisposable> disposableResources)
    {

        var provider = new ClineUsageProvider(rateLimitPolicy: rateLimitPolicy);
        usageStore.RegisterProvider(provider);
        usageStore.RegisterActivityMonitor(new ClineActivityMonitor());
        disposableResources.Add(provider);
    }
}
