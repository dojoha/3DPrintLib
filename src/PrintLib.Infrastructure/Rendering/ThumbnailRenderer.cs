using System.Numerics;
using PrintLib.Application.Library;
using PrintLib.Application.Processing;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Rendering;

/// <summary>
/// A small software renderer, so that no graphics card or library is needed. It looks like the preview of
/// the browser: seen from front right above, Z up, light blue, transparent background.
/// </summary>
public sealed class ThumbnailRenderer : IThumbnailRenderer
{
    public const int Size = 384;

    // Drawn twice as large and scaled down, which smooths the edges.
    private const int Canvas = Size * 2;
    private const float Margin = 0.06f;

    private static readonly Vector3 Forward = -Vector3.Normalize(new Vector3(1, -1, 0.8f));
    private static readonly Vector3 Right = Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitZ));
    private static readonly Vector3 Up = Vector3.Cross(Right, Forward);
    private static readonly Vector3 Light = Vector3.Normalize(new Vector3(1, -2, 3));
    private static readonly Vector3 Color = new(0xbf, 0xdc, 0xff);

    public byte[] Render(Stream content, ModelFormat format, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        IMesh mesh = format == ModelFormat.Stl ? new StlMesh(InMemory(content)) : new ThreeMfMesh(content, cancellationToken);

        // First the extent as seen by the camera, then the drawing.
        var minimum = new Vector2(float.MaxValue);
        var maximum = new Vector2(float.MinValue);
        void Measure(Vector3 point)
        {
            var projected = new Vector2(Vector3.Dot(point, Right), Vector3.Dot(point, Up));
            minimum = Vector2.Min(minimum, projected);
            maximum = Vector2.Max(maximum, projected);
        }

        mesh.Visit(
            (a, b, c) =>
            {
                if (IsFinite(a) && IsFinite(b) && IsFinite(c))
                {
                    Measure(a);
                    Measure(b);
                    Measure(c);
                }
            },
            cancellationToken);

        var extent = Math.Max(maximum.X - minimum.X, maximum.Y - minimum.Y);
        if (!float.IsFinite(extent) || extent <= 0)
        {
            throw new InvalidModelException("noSurface", "Das Modell hat keine darstellbare Fläche.");
        }

        var picture = new Picture(Canvas * (1 - (2 * Margin)) / extent, (minimum + maximum) / 2);
        mesh.Visit(picture.Draw, cancellationToken);
        return Png.Encode(picture.ScaleDown(), Size, Size);
    }

    private static MemoryStream InMemory(Stream content)
    {
        if (content is MemoryStream memory && memory.TryGetBuffer(out var buffer) && buffer.Offset == 0)
        {
            return memory;
        }

        var copy = new MemoryStream();
        content.CopyTo(copy);
        return copy;
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private sealed class Picture
    {
        private readonly float _scale;
        private readonly Vector2 _center;
        private readonly float[] _depth = new float[Canvas * Canvas];

        // Brightness of the nearest surface, 0 where there is none.
        private readonly float[] _shade = new float[Canvas * Canvas];

        public Picture(float scale, Vector2 center)
        {
            _scale = scale;
            _center = center;
            Array.Fill(_depth, float.MaxValue);
        }

        public void Draw(Vector3 a, Vector3 b, Vector3 c)
        {
            if (!IsFinite(a) || !IsFinite(b) || !IsFinite(c))
            {
                return;
            }

            var (p0, p1, p2) = (Project(a), Project(b), Project(c));
            var area = Edge(p0, p1, p2.X, p2.Y);
            if (area == 0 || !float.IsFinite(area))
            {
                return;
            }

            var left = Math.Max(0, (int)MathF.Floor(Math.Min(p0.X, Math.Min(p1.X, p2.X))));
            var right = Math.Min(Canvas - 1, (int)MathF.Ceiling(Math.Max(p0.X, Math.Max(p1.X, p2.X))));
            var top = Math.Max(0, (int)MathF.Floor(Math.Min(p0.Y, Math.Min(p1.Y, p2.Y))));
            var bottom = Math.Min(Canvas - 1, (int)MathF.Ceiling(Math.Max(p0.Y, Math.Max(p1.Y, p2.Y))));

            var shade = -1f;
            for (var y = top; y <= bottom; y++)
            {
                for (var x = left; x <= right; x++)
                {
                    var w0 = Edge(p1, p2, x + 0.5f, y + 0.5f) / area;
                    var w1 = Edge(p2, p0, x + 0.5f, y + 0.5f) / area;
                    var w2 = 1 - w0 - w1;
                    if (w0 < 0 || w1 < 0 || w2 < -1e-5f)
                    {
                        continue;
                    }

                    var depth = (w0 * p0.Z) + (w1 * p1.Z) + (w2 * p2.Z);
                    var index = (y * Canvas) + x;
                    if (depth >= _depth[index])
                    {
                        continue;
                    }

                    if (shade < 0)
                    {
                        shade = Shade(a, b, c);
                    }

                    _depth[index] = depth;
                    _shade[index] = shade;
                }
            }
        }

        public byte[] ScaleDown()
        {
            var pixels = new byte[Size * Size * 4];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var sum = 0f;
                    var covered = 0;
                    for (var i = 0; i < 4; i++)
                    {
                        var value = _shade[(((y * 2) + (i / 2)) * Canvas) + (x * 2) + (i % 2)];
                        if (value > 0)
                        {
                            sum += value;
                            covered++;
                        }
                    }

                    if (covered == 0)
                    {
                        continue;
                    }

                    var color = Color * (sum / covered);
                    var offset = ((y * Size) + x) * 4;
                    pixels[offset] = (byte)Math.Min(255, color.X);
                    pixels[offset + 1] = (byte)Math.Min(255, color.Y);
                    pixels[offset + 2] = (byte)Math.Min(255, color.Z);
                    pixels[offset + 3] = (byte)(covered * 255 / 4);
                }
            }

            return pixels;
        }

        private static float Edge(Vector3 from, Vector3 to, float x, float y) =>
            ((to.X - from.X) * (y - from.Y)) - ((to.Y - from.Y) * (x - from.X));

        private static float Shade(Vector3 a, Vector3 b, Vector3 c)
        {
            var normal = Vector3.Cross(b - a, c - a);
            var length = normal.Length();
            normal = length > 0 ? normal / length : -Forward;
            // Many files have inconsistent winding, so the side facing the camera counts.
            if (Vector3.Dot(normal, Forward) > 0)
            {
                normal = -normal;
            }

            return 0.3f + (0.25f * ((normal.Z * 0.5f) + 0.5f)) + (0.5f * Math.Max(0, Vector3.Dot(normal, Light)));
        }

        private Vector3 Project(Vector3 point) => new(
            (Canvas / 2f) + ((Vector3.Dot(point, Right) - _center.X) * _scale),
            (Canvas / 2f) - ((Vector3.Dot(point, Up) - _center.Y) * _scale),
            Vector3.Dot(point, Forward));
    }
}
