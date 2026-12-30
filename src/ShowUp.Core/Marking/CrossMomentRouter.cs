namespace ShowUp.Core.Marking;

/// <summary>A place on the page where today's cross can be drawn: the photo.</summary>
public interface ICrossSurface
{
    bool CanShow(CrossMomentInfo info);

    /// <summary>Completes as soon as the cross is decided; the surface finishes its animation on its own.</summary>
    Task<CrossMomentResult> DrawAsync(CrossMomentDrawRequest request);

    Task ShowAsync(CrossMomentInfo info);

    /// <summary>A celebration over the page has closed: the keyboard goes on from here.</summary>
    void TakeFocus();
}

public interface ICrossSurfaceHost
{
    /// <summary>Dispose when the surface leaves the page; a drawing in progress is cancelled then.</summary>
    IDisposable Register(ICrossSurface surface);
}

/// <summary>
/// Sends today's cross to the photo when there is one, and everything else to the overlay. A finished week,
/// phase or program and an earned badge get the overlay's celebration after the photo.
/// </summary>
public sealed class CrossMomentRouter(ICrossMoment overlay) : ICrossMoment, ICrossSurfaceHost
{
    private readonly List<Registration> _registrations = [];

    public Task ShowAsync(CrossMomentInfo info) =>
        !info.IsCelebration && !info.IsStruckOut && Find(info) is { } photo
            ? photo.Surface.ShowAsync(info)
            : overlay.ShowAsync(info);

    public async Task<CrossMomentResult> DrawAsync(CrossMomentDrawRequest request)
    {
        if (Find(request.Info) is not { } photo)
        {
            return await overlay.DrawAsync(request);
        }

        var drawing = photo.Surface.DrawAsync(request);
        if (await Task.WhenAny(drawing, photo.Removed) != drawing)
        {
            return CrossMomentResult.Cancelled;
        }

        var result = await drawing;
        if (result.Crossed && request.Info.IsCelebration)
        {
            // Not awaited: the cross is saved when this returns, not when the celebration is closed
            _ = CelebrateAsync(photo.Surface, result.InkJson is { } ink
                ? request.Info with { Inks = [.. request.PriorInks, ink], StrokesAfter = request.DrawnStrokesAfter }
                : request.Info);
        }

        return result;
    }

    private async Task CelebrateAsync(ICrossSurface surface, CrossMomentInfo info)
    {
        await overlay.ShowAsync(info);
        surface.TakeFocus();
    }

    public IDisposable Register(ICrossSurface surface)
    {
        Registration registration = new(this, surface);
        _registrations.Add(registration);
        return registration;
    }

    private Registration? Find(CrossMomentInfo info) =>
        info.IsToday ? _registrations.LastOrDefault(r => r.Surface.CanShow(info)) : null;

    private sealed class Registration(CrossMomentRouter owner, ICrossSurface surface) : IDisposable
    {
        private readonly TaskCompletionSource _removed = new();

        public ICrossSurface Surface => surface;

        public Task Removed => _removed.Task;

        public void Dispose()
        {
            owner._registrations.Remove(this);
            _removed.TrySetResult();
        }
    }
}
