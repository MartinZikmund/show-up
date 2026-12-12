using UIKit;
using Uno.UI.Hosting;

namespace ShowUp.iOS;

public class EntryPoint
{
    // This is the main entry point of the application.
    public static void Main(string[] args)
    {
        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App())
            .UseAppleUIKit()
            // AOT can't find the Skottie renderer by reflection; without it Lottie falls back to the managed engine.
            .LottieRenderer(Uno.UI.Composition.Skia.SkiaBackend.CreateLottieRenderer())
            .Build();

        host.Run();
    }
}
