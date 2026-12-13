// FIPinator Live - FREE and open source (AGPL-3.0). Free to use, change, share and fork.
// https://github.com/Pribilof-Hangar/fipinator-live
using Fipinator.Core;
using Xunit;

namespace Fipinator.Core.Tests;

/// <summary>The sim calls custom waypoints "ATC."; FIPinator finds their real name in the flight plan file.</summary>
public class FlightPlanNamesTests
{
    // A made-up plan in the sim's .PLN layout: an airport, a custom point (position only) and another airport.
    private const string Plan = """
        <?xml version="1.0" encoding="UTF-8"?>
        <SimBase.Document Type="AceXML" version="1,0">
          <FlightPlan.FlightPlan>
            <DepartureID>PACD</DepartureID>
            <ATCWaypoint id="PACD">
              <ATCWaypointType>Airport</ATCWaypointType>
              <WorldPosition>N55° 12' 21.00",W162° 43' 34.00",+000089.00</WorldPosition>
            </ATCWaypoint>
            <ATCWaypoint id="TESTX">
              <ATCWaypointType>User</ATCWaypointType>
              <WorldPosition>N56° 30' 50.7200",W169° 26' 29.6000",+001500.00</WorldPosition>
            </ATCWaypoint>
            <ATCWaypoint id="NOPOS">
              <ATCWaypointType>User</ATCWaypointType>
            </ATCWaypoint>
          </FlightPlan.FlightPlan>
        </SimBase.Document>
        """;

    [Fact]
    public void Reads_the_plan_points_with_positions()
    {
        var points = FlightPlanNames.Parse(Plan);
        Assert.Equal(["PACD", "TESTX"], points.Select(p => p.Id));
        Assert.Equal(56.5141, points[1].Lat, 3);
        Assert.Equal(-169.4416, points[1].Lon, 3);
    }

    [Theory]
    [InlineData("N56° 30' 50.7200\",W169° 26' 29.6000\",+001500.00", 56.5141, -169.4416)]
    [InlineData("S33° 56' 46.00\",E151° 10' 38.00\",+000021.00", -33.9461, 151.1772)]
    [InlineData("N56Â° 30' 50.72\",W169Â° 26' 29.60\",+001500.00", 56.5141, -169.4416)] // degree sign read in the wrong encoding
    public void Reads_positions(string text, double lat, double lon)
    {
        var at = FlightPlanNames.ReadPosition(text);
        Assert.NotNull(at);
        Assert.Equal(lat, at.Value.Lat, 3);
        Assert.Equal(lon, at.Value.Lon, 3);
    }

    [Fact]
    public void Finds_the_point_near_the_sims_position_only()
    {
        var points = FlightPlanNames.Parse(Plan);
        Assert.Equal("TESTX", FlightPlanNames.NameAt(points, 56.51, -169.44)); // the sim rounds a little
        Assert.Null(FlightPlanNames.NameAt(points, 57.0, -169.44));           // 29 nm away: not this point
    }

    [Theory]
    [InlineData("ATC.", true)]
    [InlineData(" atc. ", true)]
    [InlineData("", true)]
    [InlineData(null, true)]
    [InlineData("PACD", false)]
    [InlineData("ELFEE", false)]
    public void Only_unnamed_points_are_looked_up(string? simName, bool lookUp) =>
        Assert.Equal(lookUp, FlightPlanNames.NeedsLookup(simName));

    [Fact]
    public void A_real_name_from_the_sim_is_kept() =>
        Assert.Equal("ELFEE", FlightPlanNames.Resolve("ELFEE", 0, 0));
}
