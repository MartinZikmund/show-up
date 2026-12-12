using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using MZikmund.Toolkit.WinUI.Services;
using ShowUp.Core.Marking;
using ShowUp.Core.Messages;
using ShowUp.Core.Tracking;

namespace ShowUp.Core.Storage;

/// <summary>
/// The settings that follow the user across devices (marker color, cross-off style, units), kept in
/// <see cref="ISyncedSettings"/> behind plain synchronous properties. Reads come from memory; writes persist in order in the background.
/// The first <see cref="InitializeAsync"/> moves values an older build kept in per-device preferences.
/// </summary>
public sealed class SyncedPersonalization
{
    public const string MarkerColorKey = "MarkerColor";
    public const string CrossOffStyleKey = "CrossOffStyle";
    public const string UnitSystemKey = "UnitSystem";
    public const string PenThicknessKey = "PenThickness";

    private readonly ISyncedSettings _settings;
    private readonly IPreferences _legacy;
    private readonly IMessenger _messenger;
    private readonly ILogger<SyncedPersonalization> _logger;
    private readonly object _gate = new();
    private int _writes;
    private bool _accountSwitched;
    private Task _pending = Task.CompletedTask;

    /// <param name="scope">After it switches accounts, a key the new account has no value for falls back to the defaults, not the previous account's.</param>
    public SyncedPersonalization(ISyncedSettings settings, IPreferences legacy, IMessenger messenger, ILogger<SyncedPersonalization> logger, IUserScope? scope = null)
    {
        if (scope is not null)
        {
            scope.Changed += (_, _) => Volatile.Write(ref _accountSwitched, true);
        }

        _settings = settings;
        _legacy = legacy;
        _messenger = messenger;
        _logger = logger;

        // Until the first load the old per-device values keep the app looking the way it did.
        _markerColor = ParseEnum(LegacyRaw(MarkerColorKey), MarkerColor.Auto);
        _crossOffStyle = ParseEnum(LegacyRaw(CrossOffStyleKey), CrossOffStyle.DrawYourself);
        _unitSystem = ParseEnum(LegacyRaw(UnitSystemKey), MetricUnits.FromRegion());
        messenger.Register<SyncedPersonalization, DataChangedMessage>(this, static (r, _) => r.ReloadInBackground());
    }

    private MarkerColor _markerColor;
    private CrossOffStyle _crossOffStyle;
    private UnitSystem _unitSystem;
    private PenThickness _penThickness = PenThickness.Medium;

    public MarkerColor MarkerColor
    {
        get => _markerColor;
        set
        {
            _markerColor = value;
            Persist(MarkerColorKey, value);
        }
    }

    public CrossOffStyle CrossOffStyle
    {
        get => _crossOffStyle;
        set
        {
            _crossOffStyle = value;
            Persist(CrossOffStyleKey, value);
        }
    }

    public PenThickness PenThickness
    {
        get => _penThickness;
        set
        {
            _penThickness = value;
            Persist(PenThicknessKey, value);
        }
    }

    /// <summary>Seeded from the region the first time, so a later region change never relabels stored results.</summary>
    public UnitSystem UnitSystem
    {
        get => _unitSystem;
        set
        {
            _unitSystem = value;
            Persist(UnitSystemKey, value);
        }
    }

    /// <summary>Loads the synced values; a key with none yet takes the old per-device value (which is then removed) or the default.</summary>
    public async Task InitializeAsync()
    {
        _markerColor = await LoadAsync(MarkerColorKey, MarkerColor.Auto);
        _crossOffStyle = await LoadAsync(CrossOffStyleKey, CrossOffStyle.DrawYourself);
        _unitSystem = await LoadAsync(UnitSystemKey, MetricUnits.FromRegion());
        _penThickness = await LoadAsync(PenThicknessKey, PenThickness.Medium);
    }

    /// <summary>Completes when every write so far has reached the store.</summary>
    public Task FlushAsync()
    {
        lock (_gate)
        {
            return _pending;
        }
    }

    private async Task<T> LoadAsync<T>(string key, T fallback)
        where T : struct, Enum
    {
        if (await _settings.GetAsync(key) is { } stored)
        {
            return ParseEnum(stored, fallback);
        }

        var legacy = LegacyRaw(key);
        var value = ParseEnum(legacy, fallback);
        // A fresh stamp here would beat the value this account already has on the server.
        await _settings.SeedAsync(key, Raw(value));
        if (legacy is not null)
        {
            _legacy.Remove(key);
        }

        return value;
    }

    private string? LegacyRaw(string key) =>
        _legacy.TryGet<int>(key, out var raw) ? raw.ToString(CultureInfo.InvariantCulture) : null;

    private static string Raw<T>(T value)
        where T : struct, Enum => Convert.ToInt32(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);

    private static T ParseEnum<T>(string? raw, T fallback)
        where T : struct, Enum =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && Enum.IsDefined(typeof(T), number)
            ? (T)Enum.ToObject(typeof(T), number)
            : fallback;

    private void Persist<T>(string key, T value)
        where T : struct, Enum
    {
        var raw = Raw(value);
        Interlocked.Increment(ref _writes);
        lock (_gate)
        {
            _pending = WriteAfterAsync(_pending, key, raw);
        }
    }

    private async Task WriteAfterAsync(Task previous, string key, string raw)
    {
        await previous;
        try
        {
            await _settings.SetAsync(key, raw);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Saving the {Key} setting failed.", key);
        }
    }

    /// <summary>
    /// After a sign-in, claim or sync pull. A key the store has no value for is not written (a fresh row here would beat
    /// the account's own value on the next sync): after a sync pull it keeps what is in memory, after an account switch it
    /// takes the default (or the old per-device value), never the previous account's. A new marker color repaints the brushes.
    /// </summary>
    private async Task ReloadAsync()
    {
        while (true)
        {
            var writes = Volatile.Read(ref _writes);
            await FlushAsync();
            var switched = Volatile.Read(ref _accountSwitched);
            var markerColor = ParseEnum(await _settings.GetAsync(MarkerColorKey), switched ? Fallback(MarkerColorKey, MarkerColor.Auto) : _markerColor);
            var crossOffStyle = ParseEnum(await _settings.GetAsync(CrossOffStyleKey), switched ? Fallback(CrossOffStyleKey, CrossOffStyle.DrawYourself) : _crossOffStyle);
            var unitSystem = ParseEnum(await _settings.GetAsync(UnitSystemKey), switched ? Fallback(UnitSystemKey, MetricUnits.FromRegion()) : _unitSystem);
            var penThickness = ParseEnum(await _settings.GetAsync(PenThicknessKey), switched ? Fallback(PenThicknessKey, PenThickness.Medium) : _penThickness);

            // A pick made while this read would otherwise be undone by the older stored value.
            if (writes != Volatile.Read(ref _writes))
            {
                continue;
            }

            if (switched)
            {
                Volatile.Write(ref _accountSwitched, false);
            }

            var colorChanged = markerColor != _markerColor;
            _markerColor = markerColor;
            _crossOffStyle = crossOffStyle;
            _unitSystem = unitSystem;
            var thicknessChanged = penThickness != _penThickness;
            _penThickness = penThickness;
            if (thicknessChanged)
            {
                _messenger.Send(new PenThicknessChangedMessage(penThickness));
            }

            if (colorChanged)
            {
                _messenger.Send(new MarkerColorChangedMessage(markerColor));
            }

            _messenger.Send(new PersonalizationReloadedMessage());
            return;
        }
    }

    private T Fallback<T>(string key, T defaultValue)
        where T : struct, Enum => ParseEnum(LegacyRaw(key), defaultValue);

    private async void ReloadInBackground()
    {
        try
        {
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Reloading the synced settings failed.");
        }
    }
}
