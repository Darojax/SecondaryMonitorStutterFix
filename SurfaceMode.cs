namespace SecondaryMonitorStutterFix;

internal enum SurfaceMode
{
    Standard,
    Boost,
    Distributed
}

internal static class SurfaceModeExtensions
{
    internal static IReadOnlyList<SurfaceSpec> GetSurfaceSpecs(this SurfaceMode mode) => mode switch
    {
        SurfaceMode.Boost => new[]
        {
            new SurfaceSpec(new Size(400, 400), SurfacePlacement.TopRight)
        },
        SurfaceMode.Distributed => new[]
        {
            new SurfaceSpec(new Size(200, 10), SurfacePlacement.TopLeft),
            new SurfaceSpec(new Size(200, 10), SurfacePlacement.TopRight),
            new SurfaceSpec(new Size(200, 10), SurfacePlacement.BottomLeft),
            new SurfaceSpec(new Size(200, 10), SurfacePlacement.BottomRight)
        },
        _ => new[]
        {
            new SurfaceSpec(new Size(200, 10), SurfacePlacement.TopRight)
        }
    };
}

internal sealed record SurfaceSpec(Size Size, SurfacePlacement Placement);

internal enum SurfacePlacement
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight
}
