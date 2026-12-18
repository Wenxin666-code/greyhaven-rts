using Godot;
using Greyhaven;
using System;
using System.Collections.Generic;
using Surface = Greyhaven.RiverbendMap.Surface;
using Point = System.Drawing.PointF;

internal sealed partial class TerrainMesh : IDisposable
{
    private readonly RiverbendMap map;
    private readonly List<(Rect2 Bounds, int Material, ArrayMesh Mesh)> chunks = new();
    private readonly Texture2D[] materials;
    private static readonly Color[] Colors =
    {
        new("#f7faf0"), new("#dad2b9"), new("#b5b4a8"), new("#9cb49d"), new("#d5eeed"),
        new("#ebebe6"), new("#c9b39a"), new("#f7f6f1"), new("#d8d4c9"), new("#fff8e4")
    };

    private int nextChunk;
    internal bool IsFor(RiverbendMap target) => map == target;

    internal TerrainMesh(RiverbendMap map, Texture2D atlas, Texture2D sand, bool deferred = false)
    {
        this.map = map;
        materials = new Texture2D[5];
        using var image = atlas.GetImage();
        var half = image.GetSize() / 2;
        var margin = Vector2I.One * 2;
        for (int i = 0; i < 4; i++)
        {
            var offset = new Vector2I(i % 2 * half.X, i / 2 * half.Y);
            using var sample = image.GetRegion(new Rect2I(offset + margin, half - 2 * margin));
            materials[i] = ImageTexture.CreateFromImage(sample);
        }
        materials[4] = sand;
        if (!deferred) BakeNext();
    }

    // Build Godot meshes on the main thread. Spread the next scene over the radio exchange.
    internal void BakeNext(int budget = int.MaxValue)
    {
        var area = map.TerrainBounds;
        const int size = 16;
        int cols = (area.Width + size - 1) / size, rows = (area.Height + size - 1) / size;
        while (nextChunk < cols * rows && budget-- > 0)
        {
            int x = area.Left + nextChunk % cols * size;
            int y = area.Top + nextChunk / cols * size;
            nextChunk++;
            Bake(x, y, Math.Min(area.Right, x + size), Math.Min(area.Bottom, y + size));
            if (map.MountainPass && nextChunk == cols*rows) BakePassTrees();
        }
    }

    internal static Vector2 Project(float x, float y, float height = 0) =>
        new((x - y) * BattlefieldView.Axis, (x + y) * BattlefieldView.Rise - height * 15);

    internal void Draw(Node2D view, Rect2 visible)
    {
        foreach (var chunk in chunks)
            if (visible.Intersects(chunk.Bounds))
                view.DrawMesh(chunk.Mesh, chunk.Material < 0 ? null : materials[chunk.Material]);
    }

    private float CornerHeight(int x, int y, RiverbendMap.Cell cell, int dx, int dy) =>
        map.CornerHeight(x, y, cell, dx, dy);

    internal float HeightAt(Point world) => map.SurfaceHeight(world);

    private void Bake(int left, int top, int right, int bottom)
    {
        var batches = new TerrainBatch[materials.Length];
        var offset = map.YardOffset;
        var textureOrigin = Project(offset.X, offset.Y);
        for (int y = top; y < bottom; y++)
        for (int x = left; x < right; x++)
        {
            var cell = map.At(x, y);
            if (cell == null) continue;
            float x0 = x * Campaign.Tile, y0 = y * Campaign.Tile;
            float x1 = x0 + Campaign.Tile, y1 = y0 + Campaign.Tile;
            float ha = CornerHeight(x, y, cell, 0, 0), hb = CornerHeight(x, y, cell, 1, 0);
            float hc = CornerHeight(x, y, cell, 1, 1), hd = CornerHeight(x, y, cell, 0, 1);
            var a = Project(x0, y0, ha);
            var b = Project(x1, y0, hb);
            var c = Project(x1, y1, hc);
            var d = Project(x0, y1, hd);
            var tint = Colors[(int)cell.Ground] * (.965f + cell.Variation % 9 * .004f);
            if (cell.Cliff)
                tint = new Color("#a09585") * (.74f + cell.Height * (map.IsHighland ? .024f : .065f) + cell.Variation % 13 * .006f);
            if (map.IsHighland && cell.Cliff)
                tint = RidgeTint(cell, ha, hb, hc, hd);
            if (cell.Railroad && cell.Ground == Surface.Square && map.YardProps.Length == 0)
                tint = new Color("#a59a83") * (.94f + cell.Variation % 15 * .008f);
            tint.A = 1;
            int material = cell.Ground switch
            {
                Surface.Water => 2,
                Surface.Road or Surface.Ramp or Surface.Bridge => 3,
                Surface.Square or Surface.Rock => 1,
                Surface.Soil or Surface.Sand => 4,
                _ => 0
            };
            var batch = batches[material] ??= new TerrainBatch(textureOrigin);
            var period = materials[material].GetSize() * new Vector2(.32f, .22f);
            batch.Quad(a, b, c, d, tint, period);

            var east = map.At(x + 1, y);
            float eastTop = east == null ? 0 : CornerHeight(x + 1, y, east, 0, 0);
            float eastBottom = east == null ? 0 : CornerHeight(x + 1, y, east, 0, 1);
            if (hb > eastTop || hc > eastBottom)
                batch.Quad(b, c, Project(x1, y1, Math.Min(hc, eastBottom)), Project(x1, y0, Math.Min(hb, eastTop)), new Color("#666b56"), period);
            var south = map.At(x, y + 1);
            float southLeft = south == null ? 0 : CornerHeight(x, y + 1, south, 0, 0);
            float southRight = south == null ? 0 : CornerHeight(x, y + 1, south, 1, 0);
            if (hd > southLeft || hc > southRight)
                batch.Quad(c, d, Project(x0, y1, Math.Min(hd, southLeft)), Project(x1, y1, Math.Min(hc, southRight)), new Color("#777965"), period);
        }

        for (int i = 0; i < batches.Length; i++)
        {
            if (batches[i] == null) continue;
            var mesh = batches[i].Build();
            var bounds = mesh.GetAabb();
            chunks.Add((new Rect2(bounds.Position.X, bounds.Position.Y, bounds.Size.X, bounds.Size.Y), i, mesh));
        }
    }

    private sealed class TerrainBatch(Vector2 origin)
    {
        private readonly List<Vector2> vertices = new();
        private readonly List<Vector2> uv = new();
        private readonly List<Color> colors = new();

        internal void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint, Vector2 period)
        {
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(a); vertices.Add(c); vertices.Add(d);
            uv.Add((a + origin) / period); uv.Add((b + origin) / period); uv.Add((c + origin) / period);
            uv.Add((a + origin) / period); uv.Add((c + origin) / period); uv.Add((d + origin) / period);
            for (int i = 0; i < 6; i++) colors.Add(tint);
        }

        internal bool HasVertices => vertices.Count>0;

        internal void Vertex(Vector2 point, Vector2 texture, Color tint)
        {
            vertices.Add(point);
            uv.Add(texture);
            colors.Add(tint);
        }

        internal ArrayMesh Build()
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            var mesh = new ArrayMesh();
            // Keep all the native array arguments alive through the upload, even
            // during a collection between large terrain batches on chapter changes.
            var shapes = new Godot.Collections.Array<Godot.Collections.Array>();
            using var shapeStorage = (Godot.Collections.Array)shapes;
            using var lods = new Godot.Collections.Dictionary();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, shapes, lods);
            return mesh;
        }
    }

    public void Dispose()
    {
        foreach (var chunk in chunks) chunk.Mesh.Dispose();
        for (int i = 0; i < 4; i++) materials[i].Dispose();
    }
}
