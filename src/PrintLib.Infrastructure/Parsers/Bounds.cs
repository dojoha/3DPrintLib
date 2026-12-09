using PrintLib.Application.Library;
using PrintLib.Domain.Library;

namespace PrintLib.Infrastructure.Parsers;

internal struct Bounds
{
    private double _minX, _minY, _minZ, _maxX, _maxY, _maxZ;
    private bool _hasPoints;

    public void Add(double x, double y, double z)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
        {
            throw new InvalidModelException("coordinates", "Die Datei enthält ungültige Koordinaten.");
        }

        if (!_hasPoints)
        {
            (_minX, _minY, _minZ, _maxX, _maxY, _maxZ) = (x, y, z, x, y, z);
            _hasPoints = true;
            return;
        }

        _minX = Math.Min(_minX, x);
        _minY = Math.Min(_minY, y);
        _minZ = Math.Min(_minZ, z);
        _maxX = Math.Max(_maxX, x);
        _maxY = Math.Max(_maxY, y);
        _maxZ = Math.Max(_maxZ, z);
    }

    /// <summary>Adds the corners of another box after applying a 3MF transform (12 values, row vectors).</summary>
    public void Add(in Bounds other, double[] m)
    {
        if (!other._hasPoints)
        {
            return;
        }

        for (var corner = 0; corner < 8; corner++)
        {
            var x = (corner & 1) == 0 ? other._minX : other._maxX;
            var y = (corner & 2) == 0 ? other._minY : other._maxY;
            var z = (corner & 4) == 0 ? other._minZ : other._maxZ;
            Add(
                (x * m[0]) + (y * m[3]) + (z * m[6]) + m[9],
                (x * m[1]) + (y * m[4]) + (z * m[7]) + m[10],
                (x * m[2]) + (y * m[5]) + (z * m[8]) + m[11]);
        }
    }

    public readonly Dimensions? ToDimensions(double millimetresPerUnit = 1) => _hasPoints
        ? new Dimensions(
            Math.Round((_maxX - _minX) * millimetresPerUnit, 3),
            Math.Round((_maxY - _minY) * millimetresPerUnit, 3),
            Math.Round((_maxZ - _minZ) * millimetresPerUnit, 3))
        : null;
}
