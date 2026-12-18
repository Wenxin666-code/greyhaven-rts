using Godot;
using Greyhaven;
using System;
using System.Collections.Generic;

internal sealed class BattlefieldShroud : IDisposable
{
    private readonly Campaign world;
    private ArrayMesh mesh;
    private int revision = -1;
    private Rect2I window;

    private readonly TerrainMesh terrain;
    internal BattlefieldShroud(Campaign world, TerrainMesh ground)
    {
        this.world = world;
        terrain = world.HighlandMission ? ground : null;
    }

    internal void Draw(Node2D canvas, Vector2 origin, float zoom, Rect2I requested, float strength)
    {
        if (revision != world.FogRevision || requested != window)
            Rebuild(requested);
        if (mesh == null) return;
        canvas.DrawMesh(mesh, null, new Transform2D(0, Vector2.One * zoom, 0, origin), new Color("#152323", strength));
    }

    private void Rebuild(Rect2I bounds)
    {
        mesh?.Dispose();
        mesh = null;
        window = bounds;
        revision = world.FogRevision;
        var vertices = new List<Vector2>();
        var strips = new List<Rect2I>();
        var previous = new Dictionary<(int Start, int End), int>();
        var next = new Dictionary<(int Start, int End), int>();
        for (int y = bounds.Position.Y; y < bounds.End.Y; y++)
        {
            next.Clear();
            for (int x = bounds.Position.X; x < bounds.End.X;)
            {
                if (world.Seen(0, x, y)) { x++; continue; }
                int left = x++;
                while (x < bounds.End.X && !world.Seen(0, x, y)) x++;
                var key = (left, x);
                if (previous.TryGetValue(key, out int index))
                {
                    var strip = strips[index];
                    strip.Size += Vector2I.Down;
                    strips[index] = strip;
                }
                else
                {
                    index = strips.Count;
                    strips.Add(new Rect2I(left, y, x - left, 1));
                }
                next.Add(key, index);
            }
            (previous, next) = (next, previous);
        }
        foreach (var strip in strips)
        {
            if (terrain != null)
            {
                // Sweep the explored boundary along isometric columns. Sampling
                // both edges follows the slope without filling every fog cell.
                int w = strip.Size.X, h = strip.Size.Y;
                Vector2 top = Project(strip.Position.X, strip.End.Y), bottom = top;
                for (int col = 1; col <= w+h; col++)
                {
                    var a1 = Project(strip.Position.X+Math.Max(0,col-h),strip.End.Y-Math.Min(h,col));
                    var b1 = Project(strip.Position.X+Math.Min(w,col),strip.End.Y-Math.Max(0,col-w));
                    vertices.Add(top); vertices.Add(a1); vertices.Add(b1);
                    vertices.Add(top); vertices.Add(b1); vertices.Add(bottom);
                    top = a1; bottom = b1;
                }
                continue;
            }
            var a = Project(strip.Position.X, strip.Position.Y);
            var b = Project(strip.End.X, strip.Position.Y);
            var c = Project(strip.End.X, strip.End.Y);
            var d = Project(strip.Position.X, strip.End.Y);
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            vertices.Add(a); vertices.Add(c); vertices.Add(d);
        }
        if (vertices.Count == 0) return;
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    private Vector2 Project(int x, int y)
    {
        float px=world.FogOriginX+x*Campaign.FogSize, py=world.FogOriginY+y*Campaign.FogSize;
        return TerrainMesh.Project(px,py,terrain?.HeightAt(new(px,py)) ?? 0);
    }

    public void Dispose() => mesh?.Dispose();
}
