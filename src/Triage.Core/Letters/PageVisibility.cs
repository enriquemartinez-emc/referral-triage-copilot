using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Graphics.Colors;

namespace Triage.Core.Letters;

/// <summary>
/// Decides which letters on a page a reader cannot see: invisible, outside the page, tiny, or almost the same
/// colour as what is behind them. Does not notice text covered by an image or by a shape drawn over it.
/// </summary>
internal sealed class PageVisibility
{
    private const double MinPointSize = 3;

    /// <summary>1 means identical colours. Even pale grey text on white is above this.</summary>
    private const double MinContrast = 1.3;

    /// <summary>Limits the work a hostile file can cause.</summary>
    private const int MaxShapes = 500;

    private readonly PdfRectangle _area;
    private readonly List<(PdfRectangle Box, double Luminance)> _shapes;

    public PageVisibility(Page page)
    {
        _area = page.CropBox.Bounds;
        _shapes =
        [
            .. page
                .Paths.Where(p => p.IsFilled && !p.IsClipping)
                .Select(p => (Box: p.GetBoundingRectangle(), Luminance: Luminance(p.FillColor)))
                .Where(p => p is { Box: not null, Luminance: not null })
                .Select(p => (p.Box!.Value, p.Luminance!.Value))
                .TakeLast(MaxShapes),
        ];
    }

    public bool IsHidden(Letter letter)
    {
        if (letter.RenderingMode is TextRenderingMode.Neither or TextRenderingMode.NeitherClip)
        {
            return true;
        }

        var position = letter.StartBaseLine;
        if (letter.PointSize < MinPointSize || !Contains(_area, position))
        {
            return true;
        }

        // The last shape drawn is on top. Without one, the page is white.
        var background = _shapes.FindLast(s => Contains(s.Box, position))
            is { Box.Width: > 0 } shape
            ? shape.Luminance
            : 1;

        return Luminance(letter.Color) is { } ink && Contrast(ink, background) < MinContrast;
    }

    private static bool Contains(PdfRectangle box, PdfPoint point) =>
        point.X >= box.Left && point.X <= box.Right && point.Y >= box.Bottom && point.Y <= box.Top;

    /// <summary>The contrast ratio defined by WCAG 2, from 1 to 21.</summary>
    private static double Contrast(double a, double b) =>
        (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);

    /// <summary>WCAG 2 relative luminance. Null for patterns, which have no single colour.</summary>
    private static double? Luminance(IColor? color)
    {
        if (color is null or PatternColor)
        {
            return null;
        }

        var (r, g, b) = color.ToRGBValues();
        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);

        static double Linear(double channel) =>
            channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }
}
