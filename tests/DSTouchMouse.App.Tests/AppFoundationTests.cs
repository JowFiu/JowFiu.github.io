using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Protocol;
using Xunit;

namespace DSTouchMouse.App.Tests;

public sealed class AppFoundationTests
{
    [Fact]
    public void AppReferencesCoreAndExpectedTargetDefaults()
    {
        Assert.Equal(0x054C, DualSenseConstants.VendorId);
        Assert.Equal(0x0CE6, DualSenseConstants.DualSenseProductId);
        Assert.Equal(0x0DF2, DualSenseConstants.DualSenseEdgeProductId);
        Assert.False(Settings.Default.PauseInFullscreen);
        Assert.False(Settings.Default.PauseWhenSteamRunning);
        Assert.False(Settings.Default.PauseWhenDs4WindowsRunning);
        Assert.Equal(PsButtonActionMode.MinimizeNonSteamNativeSteam, Settings.Default.PsButtonAction);
        Assert.True(Settings.Default.StartWithWindows);
    }
}
