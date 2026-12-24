using AwesomeAssertions;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;
using MZikmund.Toolkit.WinUI.Services;
using ShowUp.Core.Catalog;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Infrastructure;
using ShowUp.Core.Marking;
using ShowUp.Core.Reminders;
using ShowUp.Core.Services;
using ShowUp.Core.Storage;
using ShowUp.Core.Supabase;
using ShowUp.Core.Sync;
using ShowUp.Core.Tests.ViewModels;
using ShowUp.Services;
using ShowUp.Services.Dialogs;
using ShowUp.Services.Settings;
using ShowUp.Services.Theming;

namespace ShowUp.Core.Tests.Infrastructure;

[TestClass]
public sealed class CoreServicesTests
{
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(20);

    // Factories hide cycles from ValidateOnBuild, so each service is really built, first in a container of its own.
    [TestMethod]
    [DataRow("", "")]
    [DataRow("https://project.supabase.co", "key")]
    public async Task AddShowUpCore_AnyServiceAskedForFirst_Resolves(string url, string key)
    {
        SupabaseOptions options = new() { Url = url, PublishableKey = key };

        foreach (var type in Services(options).Select(d => d.ServiceType).Where(t => t.FullName!.StartsWith("ShowUp.")).Distinct())
        {
            // A cycle deadlocks the container instead of throwing, and disposing it would wait too: give up on the whole task.
            var resolve = () => Task.Run(() => ResolveAsync(options, type)).WaitAsync(_limit);

            await resolve.Should().NotThrowAsync("{0} must resolve (a timeout means a dependency cycle)", type.Name);
        }
    }

    private static async Task ResolveAsync(SupabaseOptions options, Type type)
    {
        await using var provider = Services(options).BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        await using var scope = provider.CreateAsyncScope();
        if (scope.ServiceProvider.GetRequiredService(type) is ISyncFreshness deferred)
        {
            // It resolves the rest of its graph on first use.
            _ = deferred.Applies;
        }
    }

    private static ServiceCollection Services(SupabaseOptions options)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddShowUpCore(options);
        AddHeadServices(services);
        // The app's messenger is a process-wide static; other tests run at the same time.
        services.AddSingleton<IMessenger>(new WeakReferenceMessenger());
        return services;
    }

    /// <summary>What App.RegisterServices has to bring. A new head service that Core asks for needs a line here.</summary>
    private static void AddHeadServices(ServiceCollection services)
    {
        services.AddSingleton(new ShowUpDatabase(Path.Combine(Path.GetTempPath(), $"never-opened-{Guid.NewGuid():N}.db")));
        services.AddSingleton(new ProLinks(new Uri("https://example.com/terms"), new Uri("https://example.com/privacy")));
        services.AddSingleton<IStringLocalizer>(new FakeStringLocalizer());
        services.AddSingleton<IAppPreferences>(new FakeAppPreferences());
        services.AddSingleton(Mock.Of<IPreferences>());
        services.AddSingleton(Mock.Of<IApplication>());
        services.AddSingleton(Mock.Of<IDeviceIdProvider>());
        services.AddSingleton(Mock.Of<IBundledCatalogSource>());
        services.AddSingleton(Mock.Of<IMarkingFeedback>());
        services.AddSingleton(Mock.Of<IEntitlementService>());
        services.AddSingleton(Mock.Of<ITokenStore>());
        services.AddSingleton(Mock.Of<IReminderScheduler>());
        services.AddScoped(_ => Mock.Of<IThemeManager>());
        services.AddScoped(_ => Mock.Of<INavigationService>());
        services.AddScoped(_ => Mock.Of<ILauncherService>());
        services.AddScoped(_ => Mock.Of<IDialogService>());
        services.AddScoped(_ => Mock.Of<IConfirmationDialogService>());
        services.AddScoped(_ => Mock.Of<ICrossMoment>());
        services.AddScoped(_ => Mock.Of<ICalendarPrompts>());
        services.AddScoped(_ => Mock.Of<IBonusWorkoutDialog>());
        services.AddScoped(_ => Mock.Of<ICatchUpPrompt>());
        services.AddScoped(_ => Mock.Of<IFinishedProgramDialog>());
        services.AddScoped(_ => Mock.Of<ISessionPickerDialog>());
        services.AddScoped(_ => Mock.Of<IJournalDialogs>());
    }
}
