using CommunityToolkit.Mvvm.Messaging;
using ShowUp.Core.Accounts;
using ShowUp.Core.Catalog;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Infrastructure;
using ShowUp.Core.Marking;
using ShowUp.Core.Reminders;
using ShowUp.Core.Services;
using ShowUp.Core.Storage;
using ShowUp.Core.Supabase;
using ShowUp.Core.Sync;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;
using ShowUp.Infrastructure;
#if !HAS_UNO || __DESKTOP__
using ShowUp.Services.Auth;
#endif
using ShowUp.Services.Dialogs;
using ShowUp.Services.Entitlements;
using ShowUp.Services.Marking;
using ShowUp.Services.Navigation;
using ShowUp.Services.Rating;
using ShowUp.Services.Reminders;
using ShowUp.Services.Settings;
using ShowUp.Services.Storage;
using ShowUp.Services.Theming;
using Uno.Resizetizer;

namespace ShowUp;

public partial class App : Application, IApplication
{
    public static new App Current => (App)Application.Current;

    public IServiceProvider Services => Host!.Services;

    public string AppVersion
    {
        get
        {
            var version = Windows.ApplicationModel.Package.Current.Id.Version;
            return $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public string? WorktreeName =>
        string.IsNullOrEmpty(AppEnvironment.WorktreeName) ? null : AppEnvironment.WorktreeName;

    public App()
    {
        this.InitializeComponent();
#if !HAS_UNO
        // Our HighContrast theme dictionary already maps every custom brush to system colors.
        HighContrastAdjustment = ApplicationHighContrastAdjustment.None;
#endif
    }

    protected Window? MainWindow { get; private set; }
    protected IHost? Host { get; private set; }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        var builder = this.CreateBuilder(args)
            .Configure(host => host
#if DEBUG
                .UseEnvironment(Environments.Development)
#endif
                .UseLogging(ConfigureLogging, enableUnoLogging: true)
                .UseConfiguration(configure: configBuilder =>
                    configBuilder
                        .EmbeddedSource<App>()
                        .Section<AppConfig>()
                )
                .UseLocalization()
                .UseDefaultServiceProvider((context, options) =>
                {
                    options.ValidateScopes = true;
                    options.ValidateOnBuild = true;
                })
                .UseHttp((context, services) =>
                {
#if DEBUG
                    services.AddTransient<DelegatingHandler, DebugHttpHandler>();
#endif
                })
                .ConfigureServices(RegisterServices)
            );

        MainWindow = builder.Window;

#if DEBUG
        MainWindow.UseStudio();
#endif
        MainWindow.SetWindowIcon();

        Host = builder.Build();
        IoC.SetProvider(Host.Services);

        // Store and RevenueCat services capture the UI dispatcher when built: build them here, on the UI thread.
        Host.Services.GetRequiredService<IEntitlementService>();

        // Run app lifecycle updates
        var appPreferences = Host.Services.GetRequiredService<IAppPreferences>();
        var appUpdater = Host.Services.GetRequiredService<IAppUpdater>();
        await appUpdater.EnsureAppUpToDateAsync();
        // The account first: synced settings and every page read the signed-in user's rows.
        try
        {
            await Host.Services.GetRequiredService<AccountService>().RestoreAsync();
        }
        catch (Exception ex)
        {
            // Signed out until the user signs in again.
            Host.Services.GetRequiredService<ILogger<App>>().LogError(ex, "Restoring the Supabase session failed.");
        }
        try
        {
            await Host.Services.GetRequiredService<SyncedPersonalization>().InitializeAsync();
        }
        catch (Exception ex)
        {
            // The old per-device values stay in effect.
            Host.Services.GetRequiredService<ILogger<App>>().LogError(ex, "Loading the synced settings failed.");
        }
        // Built here so its status events come back on the UI thread.
        var sync = Host.Services.GetRequiredService<SyncService>();
        _ = sync.StartAsync();
        var catalogUpdates = Host.Services.GetRequiredService<CatalogUpdateService>();
        _ = catalogUpdates.StartAsync();
        appPreferences.LaunchCount++;
        Host.Services.GetRequiredService<MarkerBrushUpdater>().Apply();

        // Create WindowShell as root content
        if (MainWindow.Content is not WindowShell)
        {
            var shell = new WindowShell(Host.Services, MainWindow);
            MainWindow.Content = shell;
        }

        var entitlements = Host.Services.GetRequiredService<IEntitlementService>();
        RefreshThrottle activationRefresh = new(TimeProvider.System, RefreshThrottle.ActivationInterval);
        MainWindow.Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated && activationRefresh.TryEnter())
            {
                _ = entitlements.RefreshAsync();
            }
        };
        activationRefresh.TryEnter();
        _ = entitlements.RefreshAsync();

#if !HAS_UNO
        ShowUp.Platforms.Windows.Reminders.WindowsReminderScheduler.RegisterActivation(Host.Services.GetRequiredService<IMessenger>());
#endif
        var reminders = Host.Services.GetRequiredService<ReminderCoordinator>();
        _ = reminders.StartAsync();
        var strikes = Host.Services.GetRequiredService<StrikeWatcher>();
        strikes.Start();
        MainWindow.Activated += (_, e) =>
        {
            if (e.WindowActivationState != WindowActivationState.Deactivated)
            {
                _ = reminders.ResumeAsync();
                _ = sync.ResumeAsync();
                _ = catalogUpdates.ResumeAsync();
                _ = strikes.CheckAsync();
            }
        };

        MainWindow.Activate();
    }

    private static void RegisterServices(HostBuilderContext context, IServiceCollection services)
    {
        SupabaseOptions supabase = new()
        {
            Url = context.Configuration["Supabase:Url"] ?? "",
            PublishableKey = context.Configuration["Supabase:PublishableKey"] ?? "",
        };
        // First: what follows may replace a Core registration.
        services.AddShowUpCore(supabase);

        // Singleton services
        services.AddSingleton<IApplication>(sp => Current);
        services.AddSingleton<MZikmund.Toolkit.WinUI.Services.IPreferences, Preferences>();
        services.AddSingleton<IAppPreferences, AppPreferences>();
        services.AddSingleton<IDisplayRequestManager, DisplayRequestManager>();
        services.AddSingleton<IAppUpdater, Infrastructure.AppUpdater>();
        services.AddSingleton<IDeviceIdProvider, PreferencesDeviceIdProvider>();
        services.AddSingleton(_ => new ShowUpDatabase(
            Path.Combine(ApplicationData.Current.LocalFolder.Path, "showup.db"),
            // WASM only: IDBFS loads asynchronously and any StorageFolder await waits for it.
            OperatingSystem.IsBrowser()
                ? async () => await ApplicationData.Current.LocalFolder.CreateFolderAsync("db", CreationCollisionOption.OpenIfExists)
                : null));
        services.AddSingleton<IBundledCatalogSource, Services.Catalog.BundledCatalogSource>();
        services.AddSingleton<IMarkingFeedback, MarkingFeedback>();
        services.AddSingleton<IMotionPreference, MotionPreference>();
        services.AddSingleton<MarkerBrushUpdater>();
        RegisterEntitlements(context, services);
        services.AddSingleton<ITokenStore>(_ => CreateTokenStore());
#if DEBUG
        DecorateEntitlementsForDebug(services);
        SimulateSupabaseForDebug(services, supabase);
#endif
        services.AddSingleton(new ProLinks(
            new Uri(context.Configuration["Legal:TermsUrl"] is { Length: > 0 } terms ? terms : "https://github.com/MartinZikmund/show-up/blob/main/docs/terms.md"),
            new Uri(context.Configuration["Legal:PrivacyUrl"] is { Length: > 0 } privacy ? privacy : "https://github.com/MartinZikmund/show-up/blob/main/docs/privacy.md")));
        RegisterReminderScheduler(services);
        services.AddScoped<IAppRatingService, AppRatingService>();

        // Per-window scoped services
        services.AddScoped<IThemeManager, ThemeManager>();
        services.AddScoped<WindowShellProvider>();
        services.AddScoped<IWindowShellProvider>(sp => sp.GetRequiredService<WindowShellProvider>());
        services.AddScoped<IXamlRootProvider>(sp => sp.GetRequiredService<WindowShellProvider>());
        services.AddScoped<IFrameProvider, FrameProvider>();
        services.AddScoped<IDialogCoordinator, DialogCoordinator>();
        services.AddScoped<IDialogService, DialogService>();
        services.AddScoped<IConfirmationDialogService, ConfirmationDialogService>();
        services.AddScoped<ILauncherService, LauncherService>();
        services.AddScoped<IShareService, ShareService>();
        services.AddScoped<CrossMomentService>();
        services.AddScoped(sp => new CrossMomentRouter(sp.GetRequiredService<CrossMomentService>()));
        services.AddScoped<ICrossMoment>(sp => sp.GetRequiredService<CrossMomentRouter>());
        services.AddScoped<ICrossSurfaceHost>(sp => sp.GetRequiredService<CrossMomentRouter>());
        services.AddScoped<ICalendarPrompts, CalendarPrompts>();
        services.AddScoped<IBonusWorkoutDialog, BonusWorkoutDialogService>();
        services.AddScoped<ICatchUpPrompt, CatchUpPrompt>();
        services.AddScoped<IFinishedProgramDialog, FinishedProgramDialogService>();
        services.AddScoped<ISessionPickerDialog, SessionPickerDialogService>();
        services.AddScoped<IJournalDialogs, JournalDialogService>();
        services.AddScoped<IPrimaryProgramPrompt, PrimaryProgramPrompt>();
        services.AddScoped<INavigationService>(sp =>
        {
            var service = new NavigationService(sp.GetRequiredService<IFrameProvider>(), sp.GetRequiredService<ILogger<NavigationService>>());
            service.RegisterView(typeof(Views.ProgramCalendarView), typeof(ProgramCalendarViewModel));
            service.RegisterView(typeof(Views.ProgramsView), typeof(ProgramsViewModel));
            service.RegisterView(typeof(Views.ProgramDetailView), typeof(ProgramDetailViewModel));
            service.RegisterView(typeof(Views.ProgramResultsView), typeof(ProgramResultsViewModel));
            service.RegisterView(typeof(Views.HistoryView), typeof(HistoryViewModel));
            service.RegisterView(typeof(Views.StatsView), typeof(StatsViewModel));
            service.RegisterView(typeof(Views.AchievementsView), typeof(AchievementsViewModel));
            service.RegisterView(typeof(Views.SettingsView), typeof(SettingsViewModel));
            service.RegisterView(typeof(Views.ProView), typeof(ProViewModel));
            service.RegisterView(typeof(Views.RemindersView), typeof(RemindersViewModel));
            service.RegisterView(typeof(Views.ScheduleBuilderView), typeof(ScheduleBuilderViewModel));
            return service;
        });
    }

#if DEBUG
    // Settings > Debugging can then simulate a lapse on heads where Pro is simply unlocked.
    private static void DecorateEntitlementsForDebug(IServiceCollection services)
    {
        var real = services.Last(d => d.ServiceType == typeof(IEntitlementService));
        services.Remove(real);
        services.AddSingleton(sp => new DebugEntitlementOverride(real switch
        {
            { ImplementationInstance: IEntitlementService instance } => instance,
            { ImplementationFactory: { } factory } => (IEntitlementService)factory(sp),
            { ImplementationType: { } type } => (IEntitlementService)ActivatorUtilities.CreateInstance(sp, type),
            _ => throw new InvalidOperationException("The entitlement registration has no implementation."),
        }));
        services.AddSingleton<IEntitlementService>(sp => sp.GetRequiredService<DebugEntitlementOverride>());
    }
#endif

    private static void RegisterReminderScheduler(IServiceCollection services)
    {
#if __ANDROID__
        services.AddSingleton<IReminderScheduler, ShowUp.Droid.Reminders.AndroidReminderScheduler>();
#elif __IOS__
        services.AddSingleton<IReminderScheduler, ShowUp.iOS.Reminders.IosReminderScheduler>();
#elif !HAS_UNO
        services.AddSingleton<IReminderScheduler, ShowUp.Platforms.Windows.Reminders.WindowsReminderScheduler>();
#elif __WASM__
        services.AddSingleton<IReminderScheduler, ShowUp.Platforms.WebAssembly.Reminders.BrowserReminderScheduler>();
#elif __DESKTOP__
        services.AddSingleton<InAppReminderScheduler>();
        services.AddSingleton<IReminderScheduler>(sp => sp.GetRequiredService<InAppReminderScheduler>());
#else
        services.AddSingleton<IReminderScheduler, NullReminderScheduler>();
#endif
    }

#if DEBUG
    // Settings > Debugging can then sign in without a server.
    private static void SimulateSupabaseForDebug(IServiceCollection services, SupabaseOptions options)
    {
        services.AddSingleton(sp => new Services.Auth.DebugSupabaseAuth(
            sp.GetRequiredService<SupabaseAuth>(),
            sp.GetRequiredService<MZikmund.Toolkit.WinUI.Services.IPreferences>()));
        services.AddSingleton<ISupabaseAuth>(sp => sp.GetRequiredService<Services.Auth.DebugSupabaseAuth>());
        services.AddSingleton<ISupabaseRest>(sp => new Services.Sync.DebugSupabaseRest(
            sp.GetRequiredService<SupabaseRest>(),
            sp.GetRequiredService<Services.Auth.DebugSupabaseAuth>(),
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton(sp => new CloudSyncAvailability(() => options.IsConfigured || sp.GetRequiredService<Services.Auth.DebugSupabaseAuth>().Simulate));
    }
#endif

    // Where the session lives per head: see docs/supabase.md.
    private static ITokenStore CreateTokenStore()
    {
#if __ANDROID__
        return new FileTokenStore(SessionFilePath(), new ShowUp.Droid.Auth.AndroidKeystoreProtector());
#elif __IOS__
        return new ShowUp.iOS.Auth.KeychainTokenStore();
#elif !HAS_UNO
        return new FileTokenStore(SessionFilePath(), new DpapiTokenProtector());
#elif __WASM__
        return OperatingSystem.IsBrowser()
            ? new ShowUp.Platforms.WebAssembly.Auth.LocalStorageTokenStore()
            : throw new PlatformNotSupportedException();
#elif __DESKTOP__
        return new FileTokenStore(SessionFilePath(), OperatingSystem.IsWindows() ? new DpapiTokenProtector() : null);
#else
        return new FileTokenStore(SessionFilePath());
#endif
    }

#if !__WASM__ && !__IOS__
    private static string SessionFilePath() => Path.Combine(ApplicationData.Current.LocalFolder.Path, "supabase.session");
#endif

    private static void RegisterEntitlements(HostBuilderContext context, IServiceCollection services)
    {
#if __ANDROID__ || __IOS__
        Uno.RevenueCat.RevenueCatExtension.AddRevenueCat(services);
#if __ANDROID__
        var apiKey = context.Configuration["RevenueCat:AndroidApiKey"] ?? "";
#else
        var apiKey = context.Configuration["RevenueCat:AppleApiKey"] ?? "";
#endif
        services.AddSingleton<IEntitlementService>(sp => new RevenueCatEntitlementService(
            sp.GetRequiredService<Uno.RevenueCat.Services.IRevenueCatBilling>(),
            sp.GetRequiredService<IAppPreferences>(),
            sp.GetRequiredService<IStringLocalizer>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<RevenueCatEntitlementService>>(),
            apiKey));
#elif !HAS_UNO
        services.AddSingleton<IEntitlementService>(sp => new MicrosoftStoreEntitlementService(
            context.Configuration["MicrosoftStore:ProMonthlyStoreId"] ?? "",
            context.Configuration["MicrosoftStore:ProYearlyStoreId"] ?? "",
            context.Configuration["MicrosoftStore:ProLifetimeStoreId"] ?? "",
            () => WinRT.Interop.WindowNative.GetWindowHandle(Current.MainWindow),
            sp.GetRequiredService<IAppPreferences>(),
            sp.GetRequiredService<IStringLocalizer>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<MicrosoftStoreEntitlementService>>()));
#else
        services.AddSingleton<IEntitlementService, UnlockedEntitlementService>();
#endif
    }

    private static void ConfigureLogging(HostBuilderContext context, ILoggingBuilder logBuilder)
    {
        logBuilder
            .SetMinimumLevel(
                context.HostingEnvironment.IsDevelopment() ?
                    LogLevel.Information :
                    LogLevel.Warning)
            .CoreLogLevel(LogLevel.Warning);
    }
}
