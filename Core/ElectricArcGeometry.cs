namespace SyntacticWizardry.Core;

// Procedural midpoint displacement. The axial coordinate is monotonic, so
// the ribbon never folds over itself. The first and last nodes stay anchored.
public static class ElectricArcGeometry
{
    public const int Segments = 32;
    public const int ShapesPerSecond = 15;
    public const int FramesPerShape = 4;
    public const int ShapeCount = 64;
    public const int FrameCount = ShapeCount * FramesPerShape;
    public const int FramesPerSecond = ShapesPerSecond * FramesPerShape;
    public const double CycleSeconds = (double)FrameCount / FramesPerSecond;
    private static readonly float[][] shapes = Enumerable.Range(0, ShapeCount)
        .Select(CreateShape).ToArray();

    private static float[] CreateShape(int key)
    {
        var points = new float[Segments + 1];
        var random = new Random(7103 + key * 1999);
        void Subdivide(int lo, int hi, float amplitude)
        {
            if (hi - lo <= 1) return;
            int mid = (lo + hi) / 2;
            float offset = (float)(random.NextDouble() * 2 - 1) * amplitude;
            points[mid] = (points[lo] + points[hi]) * .5f + offset;
            Subdivide(lo, mid, amplitude * .58f);
            Subdivide(mid, hi, amplitude * .58f);
        }
        Subdivide(0, Segments, .16f);
        return points;
    }

    public static int FrameAt(double seconds, uint seed)
    {
        // Phase varies with block position; positive modulo keeps the animation
        // periodic and avoids ever allocating an unbounded number of meshes.
        double phase = seconds % CycleSeconds;
        if (phase < 0) phase += CycleSeconds;
        int offset = (int)(seed % FrameCount);
        return ((int)(phase * FramesPerSecond) + offset) % FrameCount;
    }

    public static float[] Path(int frame)
    {
        int normalized = ((frame % FrameCount) + FrameCount) % FrameCount;
        int key = normalized / FramesPerShape;
        float fraction = (normalized % FramesPerShape) / (float)FramesPerShape;
        // Smoothstep provides a short, rapid transition into each fresh strike
        // shape, rather than a discontinuous pop or a sinusoidal oscillation.
        float blend = fraction * fraction * (3 - 2 * fraction);
        float[] first = shapes[key], next = shapes[(key + 1) % ShapeCount];
        var result = new float[Segments + 1];
        for (int i = 0; i <= Segments; i++)
            result[i] = first[i] + (next[i] - first[i]) * blend;
        return result;
    }
}
