using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MZikmund.Toolkit.WinUI.Services;
using ShowUp.Core.Accounts;
using ShowUp.Core.Achievements;
using ShowUp.Core.Browsing;
using ShowUp.Core.Catalog;
using ShowUp.Core.CustomPrograms;
using ShowUp.Core.Entitlements;
using ShowUp.Core.Marking;
using ShowUp.Core.Messages;
using ShowUp.Core.Reminders;
using ShowUp.Core.Services;
using ShowUp.Core.Stats;
using ShowUp.Core.Storage;
using ShowUp.Core.Supabase;
using ShowUp.Core.Sync;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;
using ShowUp.Services.Dialogs;

namespace ShowUp.Core.Infrastructure;

/// <summary>
/// Core's own registrations, kept out of the head so CoreServicesTests can build the real graph: a dependency cycle
/// through a factory passes every build and only shows when the app starts.
/// </summary>
public static class CoreServices
{
    extension(IServiceCollection services)
    {
        /// <summary>The head adds the platform services these need; a later registration of the same type replaces Core's.</summary>
        public IServiceCollection AddShowUpCore(SupabaseOptions supabase)
        {
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);
            services.AddStorage();
            services.AddTracking();
            services.AddSupabase(supabase);
            services.AddViewModels();
            return services;
        }

        private void AddStorage()
        {
            services.AddSingleton<UserScope>();
            services.AddSingleton<IUserScope>(sp => sp.GetRequiredService<UserScope>());
            services.AddSingleton<SyncedPersonalization>();
            services.AddSingleton<ITrackingRepository, SqliteTrackingRepository>();
            services.AddSingleton<INotesRepository, SqliteNotesRepository>();
            services.AddSingleton<IMetricsRepository, SqliteMetricsRepository>();
            services.AddSingleton<IReminderRepository, SqliteReminderRepository>();
            services.AddSingleton<ICustomProgramRepository, SqliteCustomProgramRepository>();
            services.AddSingleton<ISyncedSettings, SqliteSyncedSettings>();
            services.AddSingleton<ILocalDataClaim, SqliteLocalDataClaim>();
            services.AddSingleton<ICatalogCache, SqliteCatalogCache>();
        }

        private void AddTracking()
        {
            services.AddSingleton<DataChangeAnnouncer>();
            services.AddSingleton<CatalogService>();
            services.AddSingleton<ICatalogService>(sp => sp.GetRequiredService<CatalogService>());
            services.AddSingleton<ICatalogUpdateTarget>(sp => sp.GetRequiredService<CatalogService>());
            services.AddSingleton<IActiveEnrollmentService, ActiveEnrollmentService>();
            services.AddSingleton<StrikeWatcher>();
            services.AddSingleton<LapseCoordinator>();
            services.AddSingleton<ICustomProgramService, CustomProgramService>();
            services.AddSingleton<IJournalService, JournalService>();
            services.AddSingleton<IScheduleQuery, ScheduleQuery>();
            services.AddSingleton<IStatsService, StatsService>();
            services.AddSingleton<IAchievementService, AchievementService>();
            services.AddSingleton<IReminderDayProvider, ReminderDayProvider>();
            services.AddSingleton<ReminderMessageBuilder>(sp => new ReminderMessageBuilder(sp.GetRequiredService<IStringLocalizer>()));
            services.AddSingleton<ReminderCoordinator>();

            // Per window
            services.AddScoped<JournalSaveGuard>();
            services.AddScoped<ICrossingCoordinator, CrossingCoordinator>();
        }

        private void AddSupabase(SupabaseOptions options)
        {
            services.AddSingleton(options);
            services.AddSingleton(sp => new SupabaseAuth(
                new HttpClient { Timeout = TimeSpan.FromSeconds(30) },
                options,
                sp.GetRequiredService<ITokenStore>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<SupabaseAuth>>()));
            services.AddSingleton<ISupabaseAuth>(sp => sp.GetRequiredService<SupabaseAuth>());
            services.AddSingleton<IAccessTokenProvider>(sp => sp.GetRequiredService<ISupabaseAuth>());
            services.AddSingleton(new CloudSyncAvailability(() => options.IsConfigured));
            services.AddSingleton(sp => new AccountService(
                sp.GetRequiredService<ISupabaseAuth>(),
                sp.GetRequiredService<ISupabaseRest>(),
                sp.GetRequiredService<UserScope>(),
                sp.GetRequiredService<IEntitlementService>(),
                sp.GetRequiredService<ILocalDataClaim>(),
                sp.GetRequiredService<IPreferences>(),
                sp.GetRequiredService<SyncedPersonalization>(),
                sp.GetRequiredService<DataChangeAnnouncer>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<AccountService>>(),
                () => sp.GetRequiredService<CloudSyncAvailability>().IsAvailable));
            services.AddSingleton(sp => new SupabaseRest(
                new HttpClient { Timeout = TimeSpan.FromSeconds(60) },
                options,
                sp.GetRequiredService<IAccessTokenProvider>()));
            services.AddSingleton<ISupabaseRest>(sp => sp.GetRequiredService<SupabaseRest>());
            services.AddSingleton(sp => new SyncEngine(
                sp.GetRequiredService<ShowUpDatabase>(),
                sp.GetRequiredService<ISupabaseRest>(),
                sp.GetRequiredService<ILogger<SyncEngine>>()));
            services.AddSingleton(sp => new SyncService(
                sp.GetRequiredService<SyncEngine>(),
                sp.GetRequiredService<ShowUpDatabase>(),
                sp.GetRequiredService<IUserScope>(),
                sp.GetRequiredService<DataChangeAnnouncer>(),
                sp.GetRequiredService<IPreferences>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<SyncService>>(),
                sp.GetRequiredService<CloudSyncAvailability>()));
            services.AddSingleton<ISyncStatus>(sp => sp.GetRequiredService<SyncService>());
            // Deferred: SyncService's graph reaches back to the enrollments, which ask for freshness.
            services.AddSingleton<ISyncFreshness>(sp => new DeferredSyncFreshness(() => sp.GetRequiredService<SyncService>()));
            services.AddSingleton<ICatalogRemote>(sp => new SupabaseCatalogRemote(sp.GetRequiredService<ISupabaseRest>(), options));
            services.AddSingleton<CatalogUpdateService>();
        }

        private void AddViewModels()
        {
            // Per window
            services.AddScoped<CatalogBrowseState>();
            services.AddScoped<WindowShellViewModel>();
            services.AddScoped<ISectionNavigator>(sp => sp.GetRequiredService<WindowShellViewModel>());

            // A new instance per navigation
            services.AddTransient<PenPickerViewModel>();
            services.AddTransient<TodayViewModel>();
            services.AddTransient<ProgramCalendarViewModel>();
            services.AddTransient<ProgramsViewModel>();
            services.AddTransient<ProgramDetailViewModel>();
            services.AddTransient<ProgramResultsViewModel>();
            services.AddTransient<DayDetailViewModel>();
            services.AddTransient<LogResultsViewModel>();
            services.AddTransient<HistoryViewModel>();
            services.AddTransient<PastProgramViewModel>();
            services.AddTransient<StatsViewModel>();
            services.AddTransient<AchievementsViewModel>();
            services.AddTransient<SettingsViewModel>();
            services.AddTransient<AccountViewModel>();
            services.AddTransient<CreditsViewModel>();
            services.AddTransient<ProViewModel>();
            services.AddTransient<RemindersViewModel>();
            services.AddTransient<ScheduleBuilderViewModel>();
        }
    }
}
