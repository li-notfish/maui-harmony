#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Graphics.Text;
using TextRunAttributes = Microsoft.Maui.Graphics.Text.ITextAttributes;

namespace Microsoft.Maui.Graphics.Platform;

public sealed partial class PlatformCanvas
{
    private IFont? _font = Graphics.Font.Default;
    private Color _fontColor = Colors.Black;
    private float _fontSize = 12f;

    private void DrawStringCore(string value, float x, float y, HorizontalAlignment horizontalAlignment)
    {
        if (string.IsNullOrEmpty(value)) return;
        ValidateAlignment(horizontalAlignment);

        using var fontCollection = new OHDrawingFontCollection();
        using var typography = BuildTypography(value, _font, _fontSize, _fontColor, horizontalAlignment, 0, fontCollection);
        typography.Layout(double.PositiveInfinity);
        var textWidth = CheckedDimension(typography.LongestLine, "text width");
        if (textWidth <= 0) return;

        // Re-layout at the measured paragraph width so alignment also applies to explicit newlines.
        typography.Layout(textWidth);
        var paintX = horizontalAlignment switch
        {
            HorizontalAlignment.Center => x - textWidth / 2f,
            HorizontalAlignment.Right => x - textWidth,
            _ => x,
        };
        typography.Paint(_canvas, paintX, y);
    }

    private void DrawStringCore(string value, float x, float y, float width, float height,
        HorizontalAlignment horizontalAlignment, VerticalAlignment verticalAlignment,
        TextFlow textFlow, float lineSpacingAdjustment)
    {
        if (string.IsNullOrEmpty(value)) return;
        ValidateBounds(width, height);
        ValidateAlignment(horizontalAlignment);
        ValidateAlignment(verticalAlignment);
        if (textFlow != TextFlow.ClipBounds && textFlow != TextFlow.OverflowBounds)
            throw new ArgumentOutOfRangeException(nameof(textFlow));
        if (!float.IsFinite(lineSpacingAdjustment) || lineSpacingAdjustment <= -1f)
            throw new ArgumentOutOfRangeException(nameof(lineSpacingAdjustment));

        using var fontCollection = new OHDrawingFontCollection();
        using var typography = BuildTypography(
            value, _font, _fontSize, _fontColor, horizontalAlignment, lineSpacingAdjustment, fontCollection);
        typography.Layout(width);
        var textHeight = CheckedDimension(typography.Height, "text height");
        var paintY = verticalAlignment switch
        {
            VerticalAlignment.Center => y + (height - textHeight) / 2f,
            VerticalAlignment.Bottom => y + height - textHeight,
            _ => y,
        };

        if (textFlow == TextFlow.OverflowBounds)
        {
            typography.Paint(_canvas, x, paintY);
            return;
        }

        _canvas.Save();
        try
        {
            _canvas.ClipRect(x, y, width, height, Antialias);
            typography.Paint(_canvas, x, paintY);
        }
        finally
        {
            _canvas.Restore();
        }
    }

    private SizeF MeasureStringCore(string value, IFont font, float fontSize)
    {
        if (string.IsNullOrEmpty(value)) return SizeF.Zero;
        ValidateFontSize(fontSize);

        using var fontCollection = new OHDrawingFontCollection();
        using var typography = BuildTypography(value, font, fontSize, Colors.Black, HorizontalAlignment.Left, 0, fontCollection);
        typography.Layout(double.PositiveInfinity);
        return new SizeF(
            CheckedDimension(typography.LongestLine, "text width"),
            CheckedDimension(typography.Height, "text height"));
    }

    private void DrawAttributedTextCore(IAttributedText? value, float x, float y, float width, float height)
    {
        if (value is null || string.IsNullOrEmpty(value.Text)) return;
        ValidateBounds(width, height);

        using var fontCollection = new OHDrawingFontCollection();
        using var typography = BuildAttributedTypography(value, width, fontCollection);
        _canvas.Save();
        try
        {
            _canvas.ClipRect(x, y, width, height, Antialias);
            typography.Paint(_canvas, x, y);
        }
        finally
        {
            _canvas.Restore();
        }
    }

    private OHDrawingTypography BuildAttributedTypography(
        IAttributedText value, double width, OHDrawingFontCollection fontCollection)
    {
        using var paragraphStyle = new OHDrawingTypographyStyle();
        paragraphStyle.SetAlignment(OHDrawingTextAlign.Left);
        using var builder = new OHDrawingTypographyBuilder(paragraphStyle, fontCollection);
        using var baseStyle = CreateTextStyle(_font, _fontSize, _fontColor, 0, null);
        var runs = value.Runs.Select(static (run, index) => (Run: run, Index: index)).ToList();
        var boundaries = new SortedSet<int> { 0, value.Text.Length };
        foreach (var entry in runs)
        {
            var run = entry.Run;
            if (run is null) throw new ArgumentException("Attributed text contains a null run.", nameof(value));
            if (run.Start < 0 || run.Length < 0 || run.Start > value.Text.Length - run.Length)
                throw new ArgumentException("An attributed text run is outside the source string.", nameof(value));
            if (run.Length == 0) continue;
            boundaries.Add(run.Start);
            boundaries.Add(run.Start + run.Length);
        }

        var segmentStyles = new List<OHDrawingTextStyle>();
        try
        {
            builder.PushStyle(baseStyle);
            var boundary = boundaries.ToArray();
            for (var index = 0; index + 1 < boundary.Length; index++)
            {
                var start = boundary[index];
                var end = boundary[index + 1];
                if (start == end) continue;

                // TypographyHandlerPushTextStyle/PopTextStyle form a native style stack.
                // Outer runs come first; equal starts use longer ranges first, then source order.
                var activeRuns = runs.Where(entry =>
                        entry.Run.Length > 0 && entry.Run.Start <= start && entry.Run.Start + entry.Run.Length >= end)
                    .OrderBy(entry => entry.Run.Start)
                    .ThenByDescending(entry => entry.Run.Start + entry.Run.Length)
                    .ThenBy(entry => entry.Index)
                    .ToList();
                if (activeRuns.Count == 0)
                {
                    builder.AddText(value.Text.Substring(start, end - start));
                    continue;
                }

                var state = CreateBaseAttributedStyleState();
                foreach (var entry in activeRuns)
                    state.Apply(entry.Run.Attributes ?? new TextAttributes());

                var style = CreateAttributedTextStyle(state);
                segmentStyles.Add(style);
                builder.PushStyle(style);
                builder.AddText(value.Text.Substring(start, end - start));
                builder.PopStyle();
            }

            var typography = builder.Build();
            typography.Layout(width);
            return typography;
        }
        finally
        {
            foreach (var style in segmentStyles) style.Dispose();
        }
    }

    private AttributedStyleState CreateBaseAttributedStyleState() => new()
    {
        FontFamily = _font?.Name,
        FontSize = _fontSize,
        Color = _fontColor,
        FontWeight = _font?.Weight ?? FontWeights.Normal,
        FontStyle = _font?.StyleType ?? FontStyleType.Normal,
        Decoration = OHDrawingTextDecoration.None,
        Background = null,
        Script = TextScript.None,
    };

    private OHDrawingTextStyle CreateAttributedTextStyle(AttributedStyleState state)
    {
        ValidateFontSize(state.FontSize);
        // MAUI exposes script as a boolean attribute. Use a deterministic typographic
        // size scale and the native baseline-shift API (positive=up, negative=down).
        const float scriptSizeScale = 0.7f;
        const float scriptBaselineScale = 0.5f;
        var nativeFontSize = state.Script == TextScript.None ? state.FontSize : state.FontSize * scriptSizeScale;
        ValidateFontSize(nativeFontSize);

        var style = new OHDrawingTextStyle(nativeFontSize, ToArgb(state.Color));
        try
        {
            style.SetFontFamily(CleanseFontFamily(state.FontFamily));
            style.SetFontWeight(state.FontWeight);
            style.SetFontStyle(state.FontStyle switch
            {
                FontStyleType.Italic => OHDrawingFontStyle.Italic,
                FontStyleType.Oblique => OHDrawingFontStyle.Oblique,
                _ => OHDrawingFontStyle.Normal,
            });
            style.SetDecoration(state.Decoration, ToArgb(state.Color));
            if (state.Background is not null)
                style.SetBackgroundColor(ToArgb(state.Background));
            if (state.Script != TextScript.None)
            {
                var direction = state.Script == TextScript.Superscript ? 1 : -1;
                style.SetBaselineShift(direction * state.FontSize * scriptBaselineScale);
            }
            AddTextShadow(style);
            return style;
        }
        catch
        {
            style.Dispose();
            throw;
        }
    }

    private void AddTextShadow(OHDrawingTextStyle style)
    {
        if (!_shadowEnabled || _shadowFilter is null) return;
        style.AddShadow(ToArgb(_shadowColor), _shadowOffsetX, _shadowOffsetY, _shadowBlur);
    }

    private enum TextScript
    {
        None,
        Subscript,
        Superscript,
    }

    private struct AttributedStyleState
    {
        public string? FontFamily;
        public float FontSize;
        public Color Color;
        public int FontWeight;
        public FontStyleType FontStyle;
        public OHDrawingTextDecoration Decoration;
        public Color? Background;
        public TextScript Script;

        public void Apply(TextRunAttributes attributes)
        {
            if (attributes.TryGetValue(TextAttribute.FontName, out var fontName))
                FontFamily = string.IsNullOrWhiteSpace(fontName) ? null : fontName;
            if (attributes.ContainsKey(TextAttribute.FontSize))
                FontSize = attributes.GetFontSize(FontSize);
            if (attributes.ContainsKey(TextAttribute.Bold))
                FontWeight = attributes.GetBold() ? FontWeights.Bold : FontWeights.Normal;
            if (attributes.ContainsKey(TextAttribute.Italic))
                FontStyle = attributes.GetItalic() ? FontStyleType.Italic : FontStyleType.Normal;
            if (attributes.ContainsKey(TextAttribute.Underline))
            {
                if (attributes.GetUnderline()) Decoration |= OHDrawingTextDecoration.Underline;
                else Decoration &= ~OHDrawingTextDecoration.Underline;
            }
            if (attributes.ContainsKey(TextAttribute.Strikethrough))
            {
                if (attributes.GetStrikethrough()) Decoration |= OHDrawingTextDecoration.LineThrough;
                else Decoration &= ~OHDrawingTextDecoration.LineThrough;
            }
            if (attributes.TryGetValue(TextAttribute.Color, out var color) && !string.IsNullOrWhiteSpace(color))
                Color = Microsoft.Maui.Graphics.Color.FromArgb(color) ?? Color;
            if (attributes.TryGetValue(TextAttribute.Background, out var background))
            {
                Background = string.IsNullOrWhiteSpace(background)
                    ? null
                    : Microsoft.Maui.Graphics.Color.FromArgb(background) ?? Background;
            }
            if (attributes.ContainsKey(TextAttribute.Subscript))
            {
                if (attributes.GetSubscript()) Script = TextScript.Subscript;
                else if (Script == TextScript.Subscript) Script = TextScript.None;
            }
            if (attributes.ContainsKey(TextAttribute.Superscript))
            {
                if (attributes.GetSuperscript()) Script = TextScript.Superscript;
                else if (Script == TextScript.Superscript) Script = TextScript.None;
            }
        }
    }

    // OH_Drawing documents physical pixels. ArkCustomDrawNode already density-scales the canvas,
    // so vp font sizes/layout widths are transformed to physical pixels once; never scale them again here.
    private OHDrawingTypography BuildTypography(string value, IFont? font, float fontSize, Color color,
        HorizontalAlignment alignment, float lineSpacingAdjustment, OHDrawingFontCollection fontCollection)
    {
        ValidateFontSize(fontSize);
        using var paragraphStyle = new OHDrawingTypographyStyle();
        paragraphStyle.SetAlignment(alignment switch
        {
            HorizontalAlignment.Center => OHDrawingTextAlign.Center,
            HorizontalAlignment.Right => OHDrawingTextAlign.Right,
            HorizontalAlignment.Justified => OHDrawingTextAlign.Justify,
            _ => OHDrawingTextAlign.Left,
        });
        using var builder = new OHDrawingTypographyBuilder(paragraphStyle, fontCollection);
        using var textStyle = CreateTextStyle(font, fontSize, color, lineSpacingAdjustment, null);
        builder.PushStyle(textStyle);
        builder.AddText(value);
        return builder.Build();
    }

    private OHDrawingTextStyle CreateTextStyle(IFont? font, float fontSize, Color color,
        float lineSpacingAdjustment, TextRunAttributes? attributes)
    {
        ValidateFontSize(fontSize);
        var style = new OHDrawingTextStyle(fontSize, ToArgb(color));
        style.SetFontFamily(CleanseFontFamily(font?.Name));
        var weight = attributes is not null && attributes.GetBold()
            ? FontWeights.Bold
            : font is null || font.Weight <= 0 ? FontWeights.Normal : font.Weight;
        style.SetFontWeight(weight);
        var italic = attributes is not null && attributes.GetItalic();
        style.SetFontStyle(italic || font?.StyleType == FontStyleType.Italic
            ? OHDrawingFontStyle.Italic
            : font?.StyleType == FontStyleType.Oblique ? OHDrawingFontStyle.Oblique : OHDrawingFontStyle.Normal);
        if (lineSpacingAdjustment != 0)
            style.SetFontHeightMultiplier(1 + lineSpacingAdjustment);
        if (attributes is not null)
        {
            var decoration = OHDrawingTextDecoration.None;
            if (attributes.GetUnderline()) decoration |= OHDrawingTextDecoration.Underline;
            if (attributes.GetStrikethrough()) decoration |= OHDrawingTextDecoration.LineThrough;
            style.SetDecoration(decoration, ToArgb(color));
        }
        AddTextShadow(style);
        return style;
    }

    private static string? CleanseFontFamily(string? fontFamily)
    {
        if (string.IsNullOrWhiteSpace(fontFamily)) return null;
        // Match Microsoft.Maui.FontManager.HarmonyOS: strip a filename extension,
        // while preserving directories and normal native family names.
        var extensionIndex = fontFamily.LastIndexOf('.');
        var separatorIndex = fontFamily.LastIndexOfAny(new[] { '/', '\\' });
        return extensionIndex > separatorIndex ? fontFamily.Substring(0, extensionIndex) : fontFamily;
    }

    private void DrawImageCore(Microsoft.Maui.Graphics.IImage image, float x, float y, float width, float height)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (width == 0 || height == 0) return;
        ValidateBounds(width, height);

        if (image is not PlatformImage platformImage)
            throw new NotSupportedException(
                $"DrawImage requires a HarmonyOS PlatformImage backed by OH_Drawing_PixelMap; " +
                $"'{image.GetType().FullName}' does not expose supported native pixels.");

        using var sampling = new OHDrawingSamplingOptions();
        // PixelMap drawing has no mask-filter overload, so draw its rectangular
        // silhouette through the same native blur+offset shadow pass first.
        DrawBrushShadow(() => _canvas.FillRect(x, y, width, height));
        _canvas.DrawPixelMap(platformImage.NativePixelMap, x, y, width, height, sampling);
    }

    private static float CheckedDimension(double value, string description)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || value > float.MaxValue)
            throw new InvalidOperationException($"OH_Drawing returned an invalid {description}: {value}.");
        return (float)value;
    }

    private static void ValidateFontSize(float fontSize)
    {
        if (!float.IsFinite(fontSize) || fontSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(fontSize));
    }

    private static void ValidateBounds(float width, float height)
    {
        if (!float.IsFinite(width) || !float.IsFinite(height) || width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Text/image bounds must be finite and positive.");
    }

    private static void ValidateAlignment(HorizontalAlignment alignment)
    {
        if (!Enum.IsDefined(alignment)) throw new ArgumentOutOfRangeException(nameof(alignment));
    }

    private static void ValidateAlignment(VerticalAlignment alignment)
    {
        if (!Enum.IsDefined(alignment)) throw new ArgumentOutOfRangeException(nameof(alignment));
    }
}
