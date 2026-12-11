// FIPinator Live - FREE and open source (AGPL-3.0). Free to use, change, share and fork.
// https://github.com/Pribilof-Hangar/fipinator-live
using Fipinator.Core;
using SkiaSharp;
using Xunit;

namespace Fipinator.Core.Tests;

/// <summary>Text from the sim (unit "text"), like the next GPS waypoint's name on the DC-6 DME/GPS gauge.</summary>
public class TextValueTests
{
    private static string DmeGps => Path.Combine(AppContext.BaseDirectory, "repo", "gauges", "dc6", "dme-gps.json");

    private static byte[] Pixels(SKBitmap bitmap) => bitmap.Bytes;

    [Fact]
    public void The_waypoint_name_is_a_text_value()
    {
        var gauge = GaugeDefinition.Load(DmeGps);
        Assert.True(gauge.Values["gps_next"].IsText);
        Assert.Equal("ULGUZ", gauge.Values["gps_next"].Text);
        Assert.False(gauge.Values["gps_dist"].IsText);
        Assert.Empty(gauge.Problems());
    }

    [Fact]
    public void Live_text_replaces_the_sample_and_blank_shows_nothing()
    {
        using var renderer = GaugeRenderer.FromFile(DmeGps);
        using var sample = renderer.Render();
        using var sampleAgain = renderer.Render(null, new Dictionary<string, string> { ["gps_next"] = "ULGUZ" });
        using var live = renderer.Render(null, new Dictionary<string, string> { ["gps_next"] = "PASN" });
        using var blank = renderer.Render(null, new Dictionary<string, string> { ["gps_next"] = "" });
        Assert.Equal(Pixels(sample), Pixels(sampleAgain));
        Assert.NotEqual(Pixels(sample), Pixels(live));
        Assert.NotEqual(Pixels(live), Pixels(blank));
        Assert.NotEqual(Pixels(sample), Pixels(blank));
    }

    [Fact]
    public void Text_values_get_no_slider_in_3000()
    {
        var gauge = GaugeDefinition.Load(DmeGps);
        Assert.DoesNotContain(GaugeValueRanges.For(gauge), r => r.Name == "gps_next");
    }

    [Fact]
    public void Spad_copy_leaves_the_name_out_and_says_so()
    {
        var gauge = GaugeDefinition.Load(DmeGps);
        Assert.Empty(SpadExport.Check(gauge));
        var parent = Directory.CreateTempSubdirectory("fipinator-spad-text").FullName;
        try
        {
            var result = SpadExport.Export(DmeGps, parent);
            Assert.Contains(result.LeftOut, l => l.Contains("waypoint name"));
        }
        finally { Directory.Delete(parent, true); }
    }
}
