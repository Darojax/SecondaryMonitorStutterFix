using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

var outputPath = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets", "SecondaryMonitorStutterFix.ico"));
var previewPath = Path.ChangeExtension(outputPath, ".preview.png");
Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
var frames = sizes.Select(size => (Size: size, Data: RenderDib(size))).ToArray();
WriteIcon(outputPath, frames);
File.WriteAllBytes(previewPath, RenderPng(256));

static Bitmap RenderBitmap(int size)
{
    const int supersampling = 4;
    var scale = size * supersampling / 256f;
    using var canvas = new Bitmap(size * supersampling, size * supersampling, PixelFormat.Format32bppArgb);
    using (var graphics = Graphics.FromImage(canvas))
    {
        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.ScaleTransform(scale, scale);

        using var darkBrush = new SolidBrush(Color.FromArgb(255, 10, 35, 66));
        using var blueBrush = new SolidBrush(Color.FromArgb(255, 36, 119, 232));
        using var screenBrush = new SolidBrush(Color.FromArgb(255, 11, 23, 48));
        using var pulsePen = new Pen(Color.FromArgb(255, 97, 242, 200), 16)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        using var silhouette = RoundedRectangle(new RectangleF(8, 18, 240, 194), 34);
        graphics.FillPath(darkBrush, silhouette);
        graphics.FillRectangle(darkBrush, 83, 194, 90, 45);
        using var basePath = RoundedRectangle(new RectangleF(45, 226, 166, 30), 15);
        graphics.FillPath(darkBrush, basePath);

        using var bezel = RoundedRectangle(new RectangleF(22, 32, 212, 166), 24);
        graphics.FillPath(blueBrush, bezel);
        using var screen = RoundedRectangle(new RectangleF(38, 48, 180, 134), 15);
        graphics.FillPath(screenBrush, screen);

        PointF[] pulse =
        [
            new(51, 119), new(82, 119), new(100, 84), new(128, 154),
            new(152, 101), new(169, 129), new(205, 129)
        ];
        graphics.DrawLines(pulsePen, pulse);
    }

    var final = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using (var graphics = Graphics.FromImage(final))
    {
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.CompositingQuality = CompositingQuality.HighQuality;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.DrawImage(canvas, new Rectangle(0, 0, size, size));
    }

    return final;
}

static byte[] RenderPng(int size)
{
    using var bitmap = RenderBitmap(size);
    using var stream = new MemoryStream();
    bitmap.Save(stream, ImageFormat.Png);
    return stream.ToArray();
}

static byte[] RenderDib(int size)
{
    using var bitmap = RenderBitmap(size);
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    var maskStride = ((size + 31) / 32) * 4;

    writer.Write((uint)40);              // BITMAPINFOHEADER size
    writer.Write(size);
    writer.Write(size * 2);              // XOR bitmap plus AND mask
    writer.Write((ushort)1);
    writer.Write((ushort)32);
    writer.Write((uint)0);               // BI_RGB
    writer.Write((uint)(size * size * 4));
    writer.Write(0);
    writer.Write(0);
    writer.Write((uint)0);
    writer.Write((uint)0);

    for (var y = size - 1; y >= 0; y--)
    {
        for (var x = 0; x < size; x++)
        {
            var color = bitmap.GetPixel(x, y);
            writer.Write(color.B);
            writer.Write(color.G);
            writer.Write(color.R);
            writer.Write(color.A);
        }
    }

    var maskRow = new byte[maskStride];
    for (var y = size - 1; y >= 0; y--)
    {
        Array.Clear(maskRow);
        for (var x = 0; x < size; x++)
        {
            if (bitmap.GetPixel(x, y).A == 0)
            {
                maskRow[x / 8] |= (byte)(0x80 >> (x % 8));
            }
        }
        writer.Write(maskRow);
    }

    return stream.ToArray();
}

static GraphicsPath RoundedRectangle(RectangleF rectangle, float radius)
{
    var diameter = radius * 2;
    var path = new GraphicsPath();
    path.AddArc(rectangle.Left, rectangle.Top, diameter, diameter, 180, 90);
    path.AddArc(rectangle.Right - diameter, rectangle.Top, diameter, diameter, 270, 90);
    path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
    path.AddArc(rectangle.Left, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
    path.CloseFigure();
    return path;
}

static void WriteIcon(string path, IReadOnlyList<(int Size, byte[] Data)> frames)
{
    using var stream = File.Create(path);
    using var writer = new BinaryWriter(stream);
    writer.Write((ushort)0);
    writer.Write((ushort)1);
    writer.Write((ushort)frames.Count);

    var offset = 6 + frames.Count * 16;
    foreach (var frame in frames)
    {
        writer.Write((byte)(frame.Size == 256 ? 0 : frame.Size));
        writer.Write((byte)(frame.Size == 256 ? 0 : frame.Size));
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write((uint)frame.Data.Length);
        writer.Write((uint)offset);
        offset += frame.Data.Length;
    }

    foreach (var frame in frames)
    {
        writer.Write(frame.Data);
    }
}
