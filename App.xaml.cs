using System.Windows;
using System.Windows.Media.Animation;
namespace FpsBoostPro;

public partial class App : Application
{
    // Caps every animation at 60 fps so the UI never does more work than it needs to.
    public App() { Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(60)); }
}
