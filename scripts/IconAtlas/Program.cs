using System.Text;
using SkiaSharp;
using Svg.Skia;

// Renders white-stroke Lucide icons into a power-of-two grid atlas (cell = 64 px) for PoseBrowser Next.
const int Cell = 64;
string here = AppContext.BaseDirectory;
string root = FindRepoRoot(here);
string toolDir = Path.Combine(root, "scripts", "IconAtlas");
string[] names = File.ReadAllLines(Path.Combine(toolDir, "icons.txt"))
    .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).Distinct().ToArray();

int cols = 1;
while (cols * cols < names.Length) cols++;
int size = 1;
while (size < cols * Cell) size *= 2;
cols = size / Cell;

using var bmp = new SKBitmap(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
using var canvas = new SKCanvas(bmp);
canvas.Clear(SKColors.Transparent);
var json = new StringBuilder();
json.Append("{\"cell\":").Append(Cell).Append(",\"size\":").Append(size).Append(",\"icons\":{");
for (int i = 0; i < names.Length; i++)
{
    string svgText = File.ReadAllText(Path.Combine(toolDir, "svg", names[i] + ".svg"))
        .Replace("currentColor", "#ffffff");
    using var svg = new SKSvg();
    using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(svgText)))
        svg.Load(ms);
    if (svg.Picture == null) throw new Exception("could not render " + names[i]);
    int x = (i % cols) * Cell, y = (i / cols) * Cell;
    var b = svg.Picture.CullRect;
    float scale = (Cell - 8) / 24f; // Lucide viewBox is 24; 4 px padding per side
    canvas.Save();
    canvas.Translate(x + 4, y + 4);
    canvas.Scale(scale);
    canvas.DrawPicture(svg.Picture);
    canvas.Restore();
    if (i > 0) json.Append(',');
    json.Append('"').Append(names[i]).Append("\":[").Append(x).Append(',').Append(y).Append(']');
}
json.Append("}}");
string assets = Path.Combine(root, "assets");
using (var img = SKImage.FromBitmap(bmp))
using (var data = img.Encode(SKEncodedImageFormat.Png, 100))
using (var fs = File.Create(Path.Combine(assets, "pb-icons.png")))
    data.SaveTo(fs);
File.WriteAllText(Path.Combine(assets, "pb-icons.json"), json.ToString());
Console.WriteLine($"atlas {size}x{size}, {names.Length} icons");

static string FindRepoRoot(string start)
{
    var d = new DirectoryInfo(start);
    while (d != null && !File.Exists(Path.Combine(d.FullName, "PoseBrowser.sln"))) d = d.Parent;
    return d?.FullName ?? throw new Exception("repo root not found");
}
