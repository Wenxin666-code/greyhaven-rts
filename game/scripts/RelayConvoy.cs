using Greyhaven;
using System;
using System.Linq;
using Point = System.Drawing.PointF;

// Presentation only. The vehicles belong to the arrival scene, never to the player's save.
internal sealed class RelayConvoy
{
    private static readonly Point[] Route = RiverbendMap.DepartureRoute().ToArray();
    private static readonly float[] Mileage = Measure();
    private static readonly float Spacing = Mileage[^1] - Mileage[^2];
    internal readonly Campaign Arrival = Campaign.OpenShimenArrival();
    internal readonly Piece Lead, Escort;

    internal RelayConvoy()
    {
        Lead = Arrival.Live(0).Single(u => u.T.Key == "mcv");
        Escort = Arrival.Live(0).Single(u => u.T.Key == "ifv");
    }

    private static float[] Measure()
    {
        var lengths = new float[Route.Length];
        for (int i = 1; i < Route.Length; i++)
            lengths[i] = lengths[i - 1] + Campaign.Dist(Route[i - 1], Route[i]);
        return lengths;
    }

    private static Point Along(float distance)
    {
        if (distance <= 0) return Route[0];
        if (distance >= Mileage[^1]) return Route[^1];
        int i = Array.BinarySearch(Mileage, distance);
        if (i >= 0) return Route[i];
        i = ~i;
        var a = Route[i - 1];
        var b = Route[i];
        float t = (distance - Mileage[i - 1]) / (Mileage[i] - Mileage[i - 1]);
        return new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    }

    // Integrate a short acceleration and braking ramp, with constant road speed in between.
    private static float Distance(float progress)
    {
        const float ramp = .085f;
        float t = Math.Clamp(progress, 0, 1);
        float edge = Math.Min(t, 1 - t);
        float travel = (edge < ramp ? edge * edge / (2 * ramp) : edge - ramp / 2) / (1 - ramp);
        return (t < .5f ? travel : 1 - travel) * Mileage[^2];
    }

    internal static Point Follow(float progress)
    {
        // Average across bends so the camera leads the column without snapping to each turn.
        float d = Distance(progress) + Spacing;
        return HarborOperation.Glide(Along(d - Campaign.Tile * 3), Along(d + Campaign.Tile * 6), .5f);
    }

    internal void Position(float progress, float clock)
    {
        float d = Distance(progress);
        Place(Lead, d + Spacing);
        Place(Escort, d);

        void Place(Piece actor, float s)
        {
            actor.P = Along(s);
            actor.Turn = actor.TurretTurn = progress >= 1 ? 3 :
                Campaign.Bearing(Along(s - Campaign.Tile), Along(s + Campaign.Tile));
            actor.Dir = (int)MathF.Round(actor.Turn) % 16;
            actor.Travel = d;
            actor.MovedAt = progress is > 0 and < 1 ? clock : -100;
        }
    }
}
