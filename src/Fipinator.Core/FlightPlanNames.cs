// FIPinator Live - FREE and open source (AGPL-3.0). Free to use, change, share and fork.
// https://github.com/Pribilof-Hangar/fipinator-live
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Fipinator.Core;

/// <summary>
/// Names for the sim's custom waypoints. MSFS 2024's GPS reports a flight plan point that is only a position
/// (no real fix, like a Tundra route point) as "ATC." in GPS WP NEXT ID (seen 2026-12-12, PMDG DC-6). The flight
/// plan file the sim wrote still has the real name, so FIPinator looks it up there by position.
/// The file: MISSIONS\Custom\CustomFlight\CUSTOMFLIGHT.PLN under the Microsoft Store package's LocalState or the
/// Steam install's Roaming folder; the newer one is the flight being flown (same rule as the DC-6 Flight Deck app).
/// A plan changed later in the sim's EFB isn't written there, so a point may not be found: then nothing is shown.
/// </summary>
public static partial class FlightPlanNames
{
    /// <summary>The name the sim gives a waypoint it has no name for.</summary>
    public const string Unnamed = "ATC.";

    /// <summary>A plan point counts as the same waypoint when it's within this distance.</summary>
    private const double MatchNm = 2;

    public sealed record Waypoint(string Id, double Lat, double Lon);

    private static readonly string Relative = Path.Combine("MISSIONS", "Custom", "CustomFlight", "CUSTOMFLIGHT.PLN");
    private static readonly Lock Gate = new();
    private static string? _cachedFile;
    private static DateTime _cachedTime;
    private static IReadOnlyList<Waypoint> _cached = [];

    /// <summary>True when the sim's waypoint name means "no name" and the plan file should be asked.</summary>
    public static bool NeedsLookup(string? simName) =>
        string.IsNullOrWhiteSpace(simName) || string.Equals(simName.Trim(), Unnamed, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The name to show: the sim's own name if it has one; else the current plan's waypoint at that position; else "".
    /// Never throws (a missing or half-written plan file just gives "").
    /// </summary>
    public static string Resolve(string? simName, double lat, double lon)
    {
        if (!NeedsLookup(simName)) return simName!.Trim();
        try { return NameAt(CurrentPlan(), lat, lon) ?? ""; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException) { return ""; }
    }

    /// <summary>The waypoint at (or within 2 nm of) the position, or null.</summary>
    public static string? NameAt(IReadOnlyList<Waypoint> plan, double lat, double lon)
    {
        Waypoint? best = null;
        var bestNm = MatchNm;
        foreach (var wp in plan)
        {
            var nm = DistanceNm(lat, lon, wp.Lat, wp.Lon);
            if (nm <= bestNm) (best, bestNm) = (wp, nm);
        }
        return best?.Id;
    }

    /// <summary>The waypoints of a .PLN file's text, in order. Points without a readable position are skipped.</summary>
    public static IReadOnlyList<Waypoint> Parse(string xml)
    {
        var list = new List<Waypoint>();
        foreach (var point in XDocument.Parse(xml).Descendants().Where(e => e.Name.LocalName == "ATCWaypoint"))
        {
            var id = point.Attribute("id")?.Value.Trim();
            var position = point.Elements().FirstOrDefault(e => e.Name.LocalName == "WorldPosition")?.Value;
            if (string.IsNullOrEmpty(id) || position is null || ReadPosition(position) is not { } at) continue;
            list.Add(new Waypoint(id, at.Lat, at.Lon));
        }
        return list;
    }

    /// <summary>Reads "N56° 30' 50.72",W169° 26' 29.60",+001500.00" as decimal degrees (north and east positive).</summary>
    public static (double Lat, double Lon)? ReadPosition(string text)
    {
        var parts = PositionPart().Matches(text);
        if (parts.Count < 2) return null;
        return (Degrees(parts[0]), Degrees(parts[1]));

        static double Degrees(Match m)
        {
            var value = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)
                + double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) / 60
                + double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) / 3600;
            return m.Groups[1].Value is "S" or "W" ? -value : value;
        }
    }

    // A hemisphere letter, then degrees, minutes and seconds separated by any non-digits (the degree sign's encoding varies).
    [GeneratedRegex(@"([NSEW])\s*(\d+)\D+?(\d+)\D+?(\d+(?:\.\d+)?)")]
    private static partial Regex PositionPart();

    private static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double rad = Math.PI / 180;
        var dLat = (lat2 - lat1) * rad;
        var dLon = (lon2 - lon1) * rad;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(lat1 * rad) * Math.Cos(lat2 * rad) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 3440.065 * 2 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>The newest plan file's waypoints, read again only when the file changes.</summary>
    private static IReadOnlyList<Waypoint> CurrentPlan()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var newest = new[]
            {
                Path.Combine(local, "Packages", "Microsoft.Limitless_8wekyb3d8bbwe", "LocalState", Relative),
                Path.Combine(roaming, "Microsoft Flight Simulator 2024", Relative),
            }
            .Where(File.Exists)
            .Select(f => (File: f, Time: File.GetLastWriteTimeUtc(f)))
            .OrderByDescending(f => f.Time)
            .FirstOrDefault();
        if (newest.File is null) return [];
        lock (Gate)
        {
            if (newest.File == _cachedFile && newest.Time == _cachedTime) return _cached;
            var plan = Parse(File.ReadAllText(newest.File));
            (_cachedFile, _cachedTime, _cached) = (newest.File, newest.Time, plan);
            return plan;
        }
    }
}
