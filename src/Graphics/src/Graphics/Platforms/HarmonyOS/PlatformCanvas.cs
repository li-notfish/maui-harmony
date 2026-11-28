// Adapts Microsoft.Maui.Graphics.ICanvas drawing operations to OH_Drawing.
// Coordinates use vp; ArkCustomDrawNode scales the identity px canvas by density.
// Text uses OH_Drawing typography and images use ImageKit-backed native PixelMaps.
// Gradients, dashes, blend modes and offset+blur shadows use OH_Drawing effects.
#nullable enable
using System;
using System.Collections.Generic;
using System.Numerics;
using HarmonyOS.Bindings.NativeNode;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Text;

namespace Microsoft.Maui.Graphics.Platform;

public sealed partial class PlatformCanvas : ICanvas, IDisposable
{
    private OHDrawingCanvas _canvas = null!;
    private uint _initialSaveCount = 1;
    private readonly OHDrawingPen _pen = new();
    private readonly OHDrawingBrush _brush = new();
    private bool _disposed;

    private Color _fillColor = Colors.Black;
    private Color _strokeColor = Colors.Black;
    private float _strokeThickness = 1f;
    private float _alpha = 1f;
    private float _strokeDashOffset;
    private BlendMode _blendMode = BlendMode.Normal;
    private SharedEffect<OHDrawingShaderEffect>? _fillShader;
    private Paint? _gradientPaint;
    private RectF _gradientRectangle;
    private SharedEffect<OHDrawingPathEffect>? _strokeDashEffect;
    private SharedEffect<OHDrawingFilter>? _shadowFilter;
    private SharedEffect<OHDrawingMaskFilter>? _shadowBlurFilter;
    private bool _shadowEnabled;
    private bool _isShadowPass;
    private float _shadowOffsetX;
    private float _shadowOffsetY;
    private float _shadowBlur;
    private Color _shadowColor = CanvasDefaults.DefaultShadowColor;
    private readonly Stack<SavedStyle> _savedStyles = new();

    // Every current field and saved snapshot owns one reference. Native Pen/Brush/Filter
    // attachments retain independent leases inside their wrappers.
    private sealed class SharedEffect<T> where T : class, IDisposable
    {
        private T? _value;
        private int _references = 1;

        public SharedEffect(T value) => _value = value;
        public T Value => _value ?? throw new ObjectDisposedException(typeof(T).Name);
        public SharedEffect<T> Retain()
        {
            _ = Value;
            checked { _references++; }
            return this;
        }
        public void Release()
        {
            if (_value is null) return;
            if (--_references == 0)
            {
                _value.Dispose();
                _value = null;
            }
        }
    }

    private sealed class SavedStyle
    {
        public SavedStyle(PlatformCanvas canvas)
        {
            FillColor = canvas._fillColor;
            StrokeColor = canvas._strokeColor;
            Alpha = canvas._alpha;
            StrokeThickness = canvas._strokeThickness;
            Antialias = canvas.Antialias;
            StrokeLineCap = canvas.StrokeLineCap;
            StrokeLineJoin = canvas.StrokeLineJoin;
            MiterLimit = canvas.MiterLimit;
            DisplayScale = canvas.DisplayScale;
            StrokeDashPattern = canvas._strokeDashPattern;
            StrokeDashOffset = canvas._strokeDashOffset;
            BlendMode = canvas._blendMode;
            ShadowEnabled = canvas._shadowEnabled;
            ShadowOffsetX = canvas._shadowOffsetX;
            ShadowOffsetY = canvas._shadowOffsetY;
            ShadowBlur = canvas._shadowBlur;
            ShadowColor = canvas._shadowColor;
            GradientPaint = canvas._gradientPaint;
            GradientRectangle = canvas._gradientRectangle;
            FillShader = canvas._fillShader?.Retain();
            StrokeDashEffect = canvas._strokeDashEffect?.Retain();
            ShadowFilter = canvas._shadowFilter?.Retain();
            ShadowBlurFilter = canvas._shadowBlurFilter?.Retain();
            TextFont = canvas._font;
            TextFontColor = canvas._fontColor;
            TextFontSize = canvas._fontSize;
        }

        public Color FillColor { get; }
        public Color StrokeColor { get; }
        public float Alpha { get; }
        public float StrokeThickness { get; }
        public bool Antialias { get; }
        public LineCap StrokeLineCap { get; }
        public LineJoin StrokeLineJoin { get; }
        public float MiterLimit { get; }
        public float DisplayScale { get; }
        public float[]? StrokeDashPattern { get; }
        public float StrokeDashOffset { get; }
        public BlendMode BlendMode { get; }
        public bool ShadowEnabled { get; }
        public float ShadowOffsetX { get; }
        public float ShadowOffsetY { get; }
        public float ShadowBlur { get; }
        public Color ShadowColor { get; }
        public Paint? GradientPaint { get; }
        public RectF GradientRectangle { get; }
        private SharedEffect<OHDrawingShaderEffect>? FillShader { get; set; }
        private SharedEffect<OHDrawingPathEffect>? StrokeDashEffect { get; set; }
        private SharedEffect<OHDrawingFilter>? ShadowFilter { get; set; }
        private SharedEffect<OHDrawingMaskFilter>? ShadowBlurFilter { get; set; }
        public IFont? TextFont { get; }
        public Color TextFontColor { get; }
        public float TextFontSize { get; }

        public void TransferEffectsTo(PlatformCanvas canvas)
        {
            canvas.ReplaceFillShader(FillShader);
            FillShader = null;
            canvas.ReplaceStrokeDashEffect(StrokeDashEffect);
            StrokeDashEffect = null;
            canvas.ReplaceShadowEffects(ShadowFilter, ShadowBlurFilter);
            ShadowFilter = null;
            ShadowBlurFilter = null;
        }

        public void ReleaseEffects()
        {
            FillShader?.Release();
            FillShader = null;
            StrokeDashEffect?.Release();
            StrokeDashEffect = null;
            ShadowFilter?.Release();
            ShadowFilter = null;
            ShadowBlurFilter?.Release();
            ShadowBlurFilter = null;
        }
    }

    public PlatformCanvas()
    {
    }

    public PlatformCanvas(OHDrawingCanvas canvas) => Canvas = canvas;

    /// <summary>
    /// Gets or sets the native canvas. The ON_DRAW callback can supply a different native pointer each frame.
    /// </summary>
    public OHDrawingCanvas Canvas
    {
        get => _canvas;
        set
        {
            _canvas = value ?? throw new ArgumentNullException(nameof(value));
            _initialSaveCount = _canvas.GetSaveCount();
        }
    }

    /// <summary>
    /// Rebinds the native canvas while reusing this adapter and its native pen and brush objects.
    /// </summary>
    internal void Bind(OHDrawingCanvas canvas) => Canvas = canvas;

    /// <summary>Clears the transient per-frame native canvas after drawing.</summary>
    internal void Unbind() => _canvas = null!;

    private uint FillColorArgb => ToArgb(_fillColor);
    private uint StrokeColorArgb => ToArgb(_strokeColor);

    private uint ToArgb(Color c, bool applyAlpha = true)
    {
        if (c is null) return 0;
        var a = (byte)(c.Alpha * (applyAlpha ? _alpha : 1f) * 255);
        return OHDrawingColorHelper.PackArgb(
            a, (byte)(c.Red * 255), (byte)(c.Green * 255), (byte)(c.Blue * 255));
    }

    // -------------------- ICanvas state --------------------

    public float Alpha
    {
        get => _alpha;
        set
        {
            if (_alpha == value) return;
            _alpha = value;
            if (_gradientPaint is not null)
                SetFillPaint(_gradientPaint, _gradientRectangle);
        }
    }
    public bool Antialias { get; set; } = true;

    public Color FillColor { get => _fillColor; set => _fillColor = value ?? Colors.Black; }
    public Color StrokeColor { get => _strokeColor; set => _strokeColor = value ?? Colors.Black; }
    public float StrokeThickness
    {
        get => _strokeThickness;
        set
        {
            var effect = CreateStrokeDashEffect(_strokeDashPattern, _strokeDashOffset, value);
            ReplaceStrokeDashEffect(effect);
            _strokeThickness = value;
        }
    }

    public LineCap StrokeLineCap { get; set; }
    public LineJoin StrokeLineJoin { get; set; }
    public float MiterLimit { get; set; } = 4f;

    private float[]? _strokeDashPattern;
    public float[]? StrokeDashPattern
    {
        get => _strokeDashPattern;
        set
        {
            var pattern = value is null ? null : (float[])value.Clone();
            var effect = CreateStrokeDashEffect(pattern, _strokeDashOffset, _strokeThickness);
            ReplaceStrokeDashEffect(effect);
            _strokeDashPattern = pattern;
        }
    }

    /// <summary>Releases all owned effects and the native pen and brush.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _pen.SetPathEffect(null);
            _pen.SetFilter(null);
            _brush.SetShaderEffect(null);
            _brush.SetFilter(null);
        }
        finally
        {
            ReleaseAllEffects();
            _brush.Dispose();
            _pen.Dispose();
            _canvas = null!;
        }
    }

    public void SetToSystemFont() => _font = Graphics.Font.Default;
    public IFont? Font { set => _font = value; }
    public Color FontColor { set => _fontColor = value ?? Colors.Black; }
    public float FontSize
    {
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            _fontSize = value;
        }
    }

    /// <summary>Gets or sets the UI scale; node drawing already uses vp, so this remains 1.</summary>
    public float DisplayScale { get; set; } = 1f;
    public float StrokeSize { set => StrokeThickness = value; }
    public float StrokeDashOffset
    {
        set
        {
            var effect = CreateStrokeDashEffect(_strokeDashPattern, value, _strokeThickness);
            ReplaceStrokeDashEffect(effect);
            _strokeDashOffset = value;
        }
    }
    public BlendMode BlendMode { set => _blendMode = value; }

    public void SaveState()
    {
        _canvas.Save();
        _savedStyles.Push(new SavedStyle(this));
    }

    public void Save() => SaveState();

    /// <summary>Restores the most recently saved native canvas and adapter style state.</summary>
    public bool RestoreState()
    {
        if (_savedStyles.Count == 0)
            return false;

        _canvas.Restore();
        var style = _savedStyles.Pop();
        _fillColor = style.FillColor;
        _strokeColor = style.StrokeColor;
        _alpha = style.Alpha;
        _strokeThickness = style.StrokeThickness;
        Antialias = style.Antialias;
        StrokeLineCap = style.StrokeLineCap;
        StrokeLineJoin = style.StrokeLineJoin;
        MiterLimit = style.MiterLimit;
        DisplayScale = style.DisplayScale;
        _strokeDashPattern = style.StrokeDashPattern;
        _strokeDashOffset = style.StrokeDashOffset;
        _blendMode = style.BlendMode;
        _font = style.TextFont;
        _fontColor = style.TextFontColor;
        _fontSize = style.TextFontSize;
        _shadowEnabled = style.ShadowEnabled;
        _shadowOffsetX = style.ShadowOffsetX;
        _shadowOffsetY = style.ShadowOffsetY;
        _shadowBlur = style.ShadowBlur;
        _shadowColor = style.ShadowColor;
        _gradientPaint = style.GradientPaint;
        _gradientRectangle = style.GradientRectangle;
        style.TransferEffectsTo(this);
        return true;
    }

    public void Restore() => RestoreState();

    /// <summary>Resets adapter state fields; native stack depth is unavailable, so this is best-effort.</summary>
    public void ResetState()
    {
        // Restore the native stack to the depth captured when this canvas was bound.
        // This keeps externally supplied canvas frames intact while allowing the next
        // SaveState/RestoreState pair to start from a clean managed/native baseline.
        if (_canvas.GetSaveCount() > _initialSaveCount)
            _canvas.RestoreToCount(_initialSaveCount);
        ReleaseAllEffects();
        _pen.SetPathEffect(null);
        _pen.SetFilter(null);
        _brush.SetShaderEffect(null);
        _brush.SetFilter(null);
        _fillColor = Colors.Black;
        _gradientPaint = null;
        _gradientRectangle = default;
        _strokeColor = Colors.Black;
        _strokeThickness = 1f;
        _strokeDashPattern = null;
        _strokeDashOffset = 0;
        _blendMode = BlendMode.Normal;
        _alpha = 1f;
        Antialias = true;
        StrokeLineCap = LineCap.Butt;
        StrokeLineJoin = LineJoin.Miter;
        MiterLimit = 4f;
        DisplayScale = 1f;
        _font = Graphics.Font.Default;
        _fontColor = Colors.Black;
        _fontSize = 12f;
        _shadowEnabled = false;
        _shadowOffsetX = 0;
        _shadowOffsetY = 0;
        _shadowBlur = 0;
        _shadowColor = CanvasDefaults.DefaultShadowColor;
    }

    public void SetFillPaint(Paint paint, RectF rectangle)
    {
        paint ??= Colors.White.AsPaint();
        SharedEffect<OHDrawingShaderEffect>? shader = null;
        Color fillColor;

        if (paint is SolidPaint solid)
        {
            fillColor = solid.Color ?? Colors.Transparent;
        }
        else if (paint is LinearGradientPaint linear)
        {
            GetGradientBuffers(linear, out var colors, out var positions);
            shader = new SharedEffect<OHDrawingShaderEffect>(
                OHDrawingShaderEffect.CreateLinearGradient(
                    (float)(rectangle.X + linear.StartPoint.X * rectangle.Width),
                    (float)(rectangle.Y + linear.StartPoint.Y * rectangle.Height),
                    (float)(rectangle.X + linear.EndPoint.X * rectangle.Width),
                    (float)(rectangle.Y + linear.EndPoint.Y * rectangle.Height),
                    colors, positions, OH_Drawing_TileMode.CLAMP));
            fillColor = Colors.White;
        }
        else if (paint is RadialGradientPaint radial)
        {
            GetGradientBuffers(radial, out var colors, out var positions);
            var radius = (float)radial.Radius * Math.Max(rectangle.Width, rectangle.Height);
            if (radius == 0)
                radius = GeometryUtil.GetDistance(rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom);
            shader = new SharedEffect<OHDrawingShaderEffect>(
                OHDrawingShaderEffect.CreateRadialGradient(
                    (float)(rectangle.X + radial.Center.X * rectangle.Width),
                    (float)(rectangle.Y + radial.Center.Y * rectangle.Height),
                    radius, colors, positions, OH_Drawing_TileMode.CLAMP));
            fillColor = Colors.White;
        }
        else
        {
            throw new NotSupportedException($"HarmonyOS fill paint '{paint.GetType().FullName}' is not supported; only solid, linear gradient and radial gradient paints are supported.");
        }

        ReplaceFillShader(shader);
        _gradientPaint = paint is LinearGradientPaint or RadialGradientPaint ? paint : null;
        _gradientRectangle = rectangle;
        _fillColor = fillColor;
    }

    public void SetShadow(SizeF offset, float blur, Color color)
    {
        if (!float.IsFinite(offset.Width) || !float.IsFinite(offset.Height))
            throw new ArgumentOutOfRangeException(nameof(offset));
        if (!float.IsFinite(blur) || blur < 0)
            throw new ArgumentOutOfRangeException(nameof(blur));

        SharedEffect<OHDrawingFilter>? filter = null;
        SharedEffect<OHDrawingMaskFilter>? blurFilter = null;
        try
        {
            filter = new SharedEffect<OHDrawingFilter>(new OHDrawingFilter());
            if (blur > 0)
            {
                blurFilter = new SharedEffect<OHDrawingMaskFilter>(
                    OHDrawingMaskFilter.CreateBlur(OH_Drawing_BlurType.NORMAL, blur));
                filter.Value.SetMaskFilter(blurFilter.Value);
            }

            ReplaceShadowEffects(filter, blurFilter);
            filter = null;
            blurFilter = null;
            _shadowOffsetX = offset.Width;
            _shadowOffsetY = offset.Height;
            _shadowBlur = blur;
            _shadowColor = color ?? Colors.Transparent;
            _shadowEnabled = true;
        }
        finally
        {
            blurFilter?.Release();
            filter?.Release();
        }
    }

    private void GetGradientBuffers(GradientPaint paint, out uint[] colors, out float[] positions)
    {
        var stops = paint.GetSortedStops();
        if (stops.Length == 0)
            throw new NotSupportedException("A HarmonyOS gradient requires at least one stop.");
        if (stops.Length == 1)
            stops = new[] { new PaintGradientStop(0, stops[0].Color), new PaintGradientStop(1, stops[0].Color) };

        colors = new uint[stops.Length];
        positions = new float[stops.Length];
        for (var i = 0; i < stops.Length; i++)
        {
            colors[i] = ToArgb(stops[i].Color.MultiplyAlpha(_alpha), applyAlpha: false);
            positions[i] = stops[i].Offset;
        }
    }

    private SharedEffect<OHDrawingPathEffect>? CreateStrokeDashEffect(
        float[]? pattern, float dashOffset, float strokeThickness)
    {
        if (pattern is null || pattern.Length == 0 || strokeThickness == 0)
            return null;
        if (!float.IsFinite(strokeThickness) || strokeThickness < 0)
            throw new ArgumentOutOfRangeException(nameof(strokeThickness));
        if (!float.IsFinite(dashOffset))
            throw new ArgumentOutOfRangeException(nameof(dashOffset));

        // Native dash effects require an even number of intervals; repeating an odd
        // pattern once preserves its intended on/off sequence.
        var count = pattern.Length % 2 == 0 ? pattern.Length : pattern.Length * 2;
        var intervals = new float[count];
        for (var i = 0; i < count; i++)
        {
            var value = pattern[i % pattern.Length];
            // OHDrawingPathEffect currently rejects zero-length intervals.
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentException("HarmonyOS dash intervals must be finite and greater than zero.", nameof(pattern));
            intervals[i] = value * strokeThickness;
            if (!float.IsFinite(intervals[i]) || intervals[i] <= 0)
                throw new ArgumentOutOfRangeException(nameof(pattern));
        }

        var phase = dashOffset * strokeThickness;
        if (!float.IsFinite(phase))
            throw new ArgumentOutOfRangeException(nameof(dashOffset));
        return new SharedEffect<OHDrawingPathEffect>(OHDrawingPathEffect.CreateDashPathEffect(intervals, phase));
    }

    private void ReplaceFillShader(SharedEffect<OHDrawingShaderEffect>? shader)
    {
        _brush.SetShaderEffect(null);
        _fillShader?.Release();
        _fillShader = shader;
    }

    private void ReplaceStrokeDashEffect(SharedEffect<OHDrawingPathEffect>? effect)
    {
        _pen.SetPathEffect(null);
        _strokeDashEffect?.Release();
        _strokeDashEffect = effect;
    }

    private void ReplaceShadowEffects(
        SharedEffect<OHDrawingFilter>? filter,
        SharedEffect<OHDrawingMaskFilter>? blurFilter)
    {
        _pen.SetFilter(null);
        _brush.SetFilter(null);
        _shadowFilter?.Release();
        _shadowBlurFilter?.Release();
        _shadowFilter = filter;
        _shadowBlurFilter = blurFilter;
    }

    private void ReleaseAllEffects()
    {
        foreach (var style in _savedStyles)
            style.ReleaseEffects();
        _savedStyles.Clear();
        _fillShader?.Release();
        _fillShader = null;
        _strokeDashEffect?.Release();
        _strokeDashEffect = null;
        _shadowFilter?.Release();
        _shadowFilter = null;
        _shadowBlurFilter?.Release();
        _shadowBlurFilter = null;
    }

    private static OH_Drawing_BlendMode ToNativeBlendMode(BlendMode mode) => mode switch
    {
        BlendMode.Normal => OH_Drawing_BlendMode.BLEND_MODE_SRC_OVER,
        BlendMode.Multiply => OH_Drawing_BlendMode.BLEND_MODE_MULTIPLY,
        BlendMode.Screen => OH_Drawing_BlendMode.BLEND_MODE_SCREEN,
        BlendMode.Overlay => OH_Drawing_BlendMode.BLEND_MODE_OVERLAY,
        BlendMode.Darken => OH_Drawing_BlendMode.BLEND_MODE_DARKEN,
        BlendMode.Lighten => OH_Drawing_BlendMode.BLEND_MODE_LIGHTEN,
        BlendMode.ColorDodge => OH_Drawing_BlendMode.BLEND_MODE_COLOR_DODGE,
        BlendMode.ColorBurn => OH_Drawing_BlendMode.BLEND_MODE_COLOR_BURN,
        BlendMode.SoftLight => OH_Drawing_BlendMode.BLEND_MODE_SOFT_LIGHT,
        BlendMode.HardLight => OH_Drawing_BlendMode.BLEND_MODE_HARD_LIGHT,
        BlendMode.Difference => OH_Drawing_BlendMode.BLEND_MODE_DIFFERENCE,
        BlendMode.Exclusion => OH_Drawing_BlendMode.BLEND_MODE_EXCLUSION,
        BlendMode.Hue => OH_Drawing_BlendMode.BLEND_MODE_HUE,
        BlendMode.Saturation => OH_Drawing_BlendMode.BLEND_MODE_SATURATION,
        BlendMode.Color => OH_Drawing_BlendMode.BLEND_MODE_COLOR,
        BlendMode.Luminosity => OH_Drawing_BlendMode.BLEND_MODE_LUMINOSITY,
        BlendMode.Clear => OH_Drawing_BlendMode.BLEND_MODE_CLEAR,
        BlendMode.Copy => OH_Drawing_BlendMode.BLEND_MODE_SRC,
        BlendMode.SourceIn => OH_Drawing_BlendMode.BLEND_MODE_SRC_IN,
        BlendMode.SourceOut => OH_Drawing_BlendMode.BLEND_MODE_SRC_OUT,
        BlendMode.SourceAtop => OH_Drawing_BlendMode.BLEND_MODE_SRC_ATOP,
        BlendMode.DestinationOver => OH_Drawing_BlendMode.BLEND_MODE_DST_OVER,
        BlendMode.DestinationIn => OH_Drawing_BlendMode.BLEND_MODE_DST_IN,
        BlendMode.DestinationOut => OH_Drawing_BlendMode.BLEND_MODE_DST_OUT,
        BlendMode.DestinationAtop => OH_Drawing_BlendMode.BLEND_MODE_DST_ATOP,
        BlendMode.Xor => OH_Drawing_BlendMode.BLEND_MODE_XOR,
        // OH_Drawing has no distinct PLUS_DARKER; DARKEN is the closest native mode.
        BlendMode.PlusDarker => OH_Drawing_BlendMode.BLEND_MODE_DARKEN,
        BlendMode.PlusLighter => OH_Drawing_BlendMode.BLEND_MODE_PLUS,
        _ => throw new NotSupportedException($"Blend mode '{mode}' is not supported by HarmonyOS."),
    };

    // -------------------- Rectangles / ellipses / arcs --------------------

    public void DrawRectangle(float x, float y, float width, float height)
        => DrawWithPen(() => _canvas.DrawRect(x, y, width, height));

    public void DrawRectangle(RectF rect) => DrawRectangle(rect.X, rect.Y, rect.Width, rect.Height);

    public void FillRectangle(float x, float y, float width, float height)
    {
        DrawWithBrush(() => _canvas.FillRect(x, y, width, height));
    }

    public void DrawEllipse(float x, float y, float width, float height)
    {
        if (_strokeThickness <= 0) return;
        using var path = BuildPath(p => AddEllipseArcs(p, x, y, width, height));
        DrawWithPen(() => _canvas.DrawPath(path));
    }

    public void DrawEllipse(RectF rect) => DrawEllipse(rect.X, rect.Y, rect.Width, rect.Height);

    public void FillEllipse(float x, float y, float width, float height)
    {
        using var path = BuildPath(p => { AddEllipseArcs(p, x, y, width, height); p.Close(); }, winding: true);
        DrawWithBrush(() => _canvas.DrawPath(path));
    }

    public void FillEllipse(RectF rect) => FillEllipse(rect.X, rect.Y, rect.Width, rect.Height);

    public void DrawArc(float x, float y, float width, float height, float startAngle, float sweepAngle, bool clockwise, bool close)
    {
        if (_strokeThickness <= 0) return;
        var sweep = clockwise ? sweepAngle : -sweepAngle;
        using var path = BuildPath(p => AddArcSweep(p, x, y, x + width, y + height, startAngle, sweep));
        DrawWithPen(() => _canvas.DrawPath(path));
    }

    public void FillArc(float x, float y, float width, float height, float startAngle, float sweepAngle, bool clockwise)
    {
        var sweep = clockwise ? sweepAngle : -sweepAngle;
        using var path = BuildPath(p =>
        {
            AddArcSweep(p, x, y, x + width, y + height, startAngle, sweep);
            p.Close();
        }, winding: true);
        DrawWithBrush(() => _canvas.DrawPath(path));
    }

    public void DrawLine(float x1, float y1, float x2, float y2)
    {
        if (_strokeThickness <= 0) return;
        if (_strokeDashEffect is null)
        {
            DrawWithPen(() => _canvas.DrawLine(x1, y1, x2, y2));
            return;
        }

        // A path guarantees that the native dash effect and phase are applied.
        using var path = BuildPath(p => p.MoveTo(x1, y1).LineTo(x2, y2));
        DrawWithPen(() => _canvas.DrawPath(path));
    }

    // -------------------- Paths and clipping --------------------

    public void DrawPath(PathF path)
    {
        if (_strokeThickness <= 0) return;
        using var p = ToNativePath(path, winding: false);
        DrawWithPen(() => _canvas.DrawPath(p));
    }

    public void FillPath(PathF path, WindingMode windingMode)
    {
        using var p = ToNativePath(path, winding: windingMode == WindingMode.NonZero);
        DrawWithBrush(() => _canvas.DrawPath(p));
    }

    public void ClipRectangle(float x, float y, float width, float height)
        => _canvas.ClipRect(x, y, width, height, Antialias);

    public void ClipRectangle(RectF rect) => ClipRectangle(rect.X, rect.Y, rect.Width, rect.Height);

    /// <summary>Subtracts a rectangle from the current clip using OH_Drawing DIFFERENCE.</summary>
    public void SubtractFromClip(float x, float y, float width, float height)
        => _canvas.ClipRectDifference(x, y, width, height, Antialias);

    public void SubtractFromClip(RectF rect) => SubtractFromClip(rect.X, rect.Y, rect.Width, rect.Height);

    // -------------------- OH_Drawing typography --------------------

    public void DrawString(string value, float x, float y, HorizontalAlignment horizontalAlignment = HorizontalAlignment.Left)
        => DrawStringCore(value, x, y, horizontalAlignment);

    public void DrawString(string value, float x, float y, float width, float height,
        HorizontalAlignment horizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment verticalAlignment = VerticalAlignment.Top,
        TextFlow textFlow = TextFlow.ClipBounds, float lineSpacingAdjustment = 0)
        => DrawStringCore(value, x, y, width, height, horizontalAlignment, verticalAlignment, textFlow, lineSpacingAdjustment);

    public void DrawString(string value, RectF rect,
        HorizontalAlignment horizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment verticalAlignment = VerticalAlignment.Top,
        TextFlow textFlow = TextFlow.ClipBounds, float lineSpacingAdjustment = 0)
        => DrawString(value, rect.X, rect.Y, rect.Width, rect.Height,
            horizontalAlignment, verticalAlignment, textFlow, lineSpacingAdjustment);

    public void DrawText(IAttributedText? value, float x, float y, float width, float height)
        => DrawAttributedTextCore(value, x, y, width, height);


    public void FillRectangle(RectF rect) => FillRectangle(rect.X, rect.Y, rect.Width, rect.Height);

    public void DrawRoundedRectangle(float x, float y, float width, float height, float cornerRadius)
    {
        if (_strokeThickness <= 0) return;
        var r = ClampRadius(cornerRadius, width, height);
        DrawWithPen(() => _canvas.DrawRoundRect(x, y, width, height, r, r));
    }

    public void DrawRoundedRectangle(RectF rect, float cornerRadius)
        => DrawRoundedRectangle(rect.X, rect.Y, rect.Width, rect.Height, cornerRadius);

    public void FillRoundedRectangle(float x, float y, float width, float height, float cornerRadius)
    {
        var r = ClampRadius(cornerRadius, width, height);
        DrawWithBrush(() => _canvas.FillRoundRect(x, y, width, height, r, r));
    }

    public void FillRoundedRectangle(RectF rect, float cornerRadius)
        => FillRoundedRectangle(rect.X, rect.Y, rect.Width, rect.Height, cornerRadius);

    public void DrawImage(Microsoft.Maui.Graphics.IImage image, float x, float y, float width, float height)
        => DrawImageCore(image, x, y, width, height);

    // -------------------- Transforms --------------------

    public void Rotate(float degrees, float x, float y) => _canvas.Rotate(degrees, x, y);

    public void Rotate(float degrees) => _canvas.Rotate(degrees, 0, 0);

    public void Scale(float sx, float sy) => _canvas.Scale(sx, sy);

    public void Translate(float tx, float ty) => _canvas.Translate(tx, ty);

    /// <summary>Concatenates a complete affine transform, including both skew components.</summary>
    public void ConcatenateTransform(Matrix3x2 transform)
    {
        // OH_Drawing uses Skia row-major order. Preserve the complete affine
        // transform instead of decomposing it and dropping M21/M12 shear.
        using var matrix = new OHDrawingMatrix(
            scaleX: transform.M11,
            skewX: transform.M21,
            transX: transform.M31,
            skewY: transform.M12,
            scaleY: transform.M22,
            transY: transform.M32);
        _canvas.ConcatMatrix(matrix);
    }

    // -------------------- Path clipping --------------------

    public void ClipPath(PathF path, WindingMode windingMode = WindingMode.NonZero)
    {
        using var p = ToNativePath(path, winding: windingMode == WindingMode.NonZero);
        _canvas.ClipPath(p, Antialias);
    }

    // -------------------- Native image and typography measurement --------------------

    public SizeF GetStringSize(string value, IFont font, float fontSize)
        => MeasureStringCore(value, font, fontSize);

    public SizeF GetStringSize(string value, IFont font, float fontSize,
        HorizontalAlignment horizontalAlignment, VerticalAlignment verticalAlignment)
        => MeasureStringCore(value, font, fontSize);

    // -------------------- Internal helpers --------------------

    /// <summary>Builds a native path and sets its fill rule; winding=true selects NonZero.</summary>
    private OHDrawingPath BuildPath(Action<OHDrawingPath> build, bool winding = false)
    {
        var path = new OHDrawingPath();
        path.SetFillStyle(winding ? WindingNonZero : WindingEvenOdd);
        build(path);
        return path;
    }

    /// <summary>
    /// Builds a full ellipse from two 180-degree arcs because a single 360-degree ArcTo sweep degenerates.
    /// </summary>
    private static void AddEllipseArcs(OHDrawingPath p, float x, float y, float w, float h)
    {
        p.ArcTo(x, y, x + w, y + h, 0, 180);
        p.ArcTo(x, y, x + w, y + h, 180, 180);
    }

    /// <summary>
    /// Splits arcs whose absolute sweep exceeds 180 degrees into two segments to avoid native degeneration.
    /// </summary>
    private static void AddArcSweep(OHDrawingPath p,
        float x1, float y1, float x2, float y2, float startAngle, float sweepAngle)
    {
        if (MathF.Abs(sweepAngle) <= 180f)
        {
            p.ArcTo(x1, y1, x2, y2, startAngle, sweepAngle);
            return;
        }
        var sign = MathF.Sign(sweepAngle);
        p.ArcTo(x1, y1, x2, y2, startAngle, 180f * sign);
        p.ArcTo(x1, y1, x2, y2, startAngle + 180f * sign, (MathF.Abs(sweepAngle) - 180f) * sign);
    }

    /// <summary>Maps every MAUI PathF operation (Move/Line/Quad/Cubic/Arc/Close) to a native path.</summary>
    private OHDrawingPath ToNativePath(PathF path, bool winding)
    {
        var native = new OHDrawingPath();
        native.SetFillStyle(winding ? WindingNonZero : WindingEvenOdd);
        for (var s = 0; s < path.OperationCount; s++)
        {
            var type = path.GetSegmentInfo(s, out var pt, out var arcAngleIndex, out _);
            switch (type)
            {
                case PathOperation.Move:
                    native.MoveTo(path[pt].X, path[pt].Y);
                    break;
                case PathOperation.Line:
                    native.LineTo(path[pt].X, path[pt].Y);
                    break;
                case PathOperation.Quad:
                    native.QuadBezier(path[pt].X, path[pt].Y, path[pt + 1].X, path[pt + 1].Y);
                    break;
                case PathOperation.Cubic:
                    native.CubicBezier(
                        path[pt].X, path[pt].Y,
                        path[pt + 1].X, path[pt + 1].Y,
                        path[pt + 2].X, path[pt + 2].Y);
                    break;
                case PathOperation.Arc:
                    // (pt, pt+1) are opposite ellipse bounds corners; GetArcAngle supplies start and end angles.
                    native.ArcTo(
                        MathF.Min(path[pt].X, path[pt + 1].X), MathF.Min(path[pt].Y, path[pt + 1].Y),
                        MathF.Max(path[pt].X, path[pt + 1].X), MathF.Max(path[pt].Y, path[pt + 1].Y),
                        path.GetArcAngle(arcAngleIndex),
                        path.GetArcAngle(arcAngleIndex + 1) - path.GetArcAngle(arcAngleIndex));
                    break;
                case PathOperation.Close:
                    native.Close();
                    break;
            }
        }
        return native;
    }

    private bool HasShadow => _shadowEnabled && _shadowFilter is not null && !_isShadowPass;

    private void ApplyPen(bool shadowPass = false)
    {
        _pen.Reset();
        _pen.SetColor(ToArgb(shadowPass ? _shadowColor : _strokeColor));
        _pen.SetWidth(StrokeThickness);
        _pen.SetMiterLimit(MiterLimit);
        _pen.SetCap(StrokeLineCap switch
        {
            LineCap.Round => CapRound,
            LineCap.Square => CapSquare,
            _ => CapFlat,
        });
        _pen.SetJoin(StrokeLineJoin switch
        {
            LineJoin.Round => JoinRound,
            LineJoin.Bevel => JoinBevel,
            _ => JoinMiter,
        });
        _pen.SetAntiAlias(Antialias);
        _pen.SetPathEffect(_strokeDashEffect?.Value);
        _pen.SetBlendMode(ToNativeBlendMode(_blendMode));
        _pen.SetFilter(shadowPass ? _shadowFilter!.Value : null);
    }

    private void ApplyBrush(bool shadowPass = false)
    {
        _brush.Reset();
        _brush.SetColor(shadowPass
            ? ToArgb(_shadowColor)
            : _fillShader is null ? FillColorArgb : ToArgb(Colors.White, applyAlpha: false));
        _brush.SetAntiAlias(Antialias);
        _brush.SetBlendMode(ToNativeBlendMode(_blendMode));
        _brush.SetShaderEffect(shadowPass ? null : _fillShader?.Value);
        _brush.SetFilter(shadowPass ? _shadowFilter!.Value : null);
    }

    private void DrawShadowPass(Action draw)
    {
        if (!HasShadow) return;
        _canvas.Save();
        var wasShadowPass = _isShadowPass;
        try
        {
            _isShadowPass = true;
            _canvas.Translate(_shadowOffsetX, _shadowOffsetY);
            draw();
        }
        finally
        {
            _isShadowPass = wasShadowPass;
            _canvas.Restore();
        }
    }

    private void DrawWithShadow(Action<bool> drawPass)
    {
        if (HasShadow)
            DrawShadowPass(() => drawPass(true));
        drawPass(false);
    }

    private void DrawShadowOnly(Action<bool> drawPass)
    {
        if (HasShadow)
            DrawShadowPass(() => drawPass(true));
    }

    private void DrawPenPass(Action draw, bool shadowPass)
    {
        try
        {
            ApplyPen(shadowPass);
            _canvas.AttachPen(_pen);
            draw();
        }
        finally
        {
            _canvas.DetachPen();
            _pen.SetPathEffect(null);
            _pen.SetFilter(null);
        }
    }

    private void DrawBrushPass(Action draw, bool shadowPass)
    {
        try
        {
            ApplyBrush(shadowPass);
            _canvas.AttachBrush(_brush);
            draw();
        }
        finally
        {
            _canvas.DetachBrush();
            _brush.SetShaderEffect(null);
            _brush.SetFilter(null);
        }
    }

    private void DrawWithPen(Action draw)
    {
        if (_strokeThickness <= 0) return;
        DrawWithShadow(shadowPass => DrawPenPass(draw, shadowPass));
    }

    private void DrawWithBrush(Action draw)
        => DrawWithShadow(shadowPass => DrawBrushPass(draw, shadowPass));

    private void DrawBrushShadow(Action draw)
        => DrawShadowOnly(shadowPass => DrawBrushPass(draw, shadowPass));

    /// <summary>Clamps the corner radius to half the rectangle's shorter side.</summary>
    internal static float ClampRadius(float cornerRadius, float width, float height)
    {
        if (cornerRadius <= 0 || width <= 0 || height <= 0)
            return 0;
        var half = MathF.Min(width, height) / 2f;
        return MathF.Min(cornerRadius, half);
    }

    // OH_Drawing enum constants (drawing_pen.h / drawing_path.h).
    private const int CapFlat = 0, CapRound = 1, CapSquare = 2;
    private const int JoinMiter = 0, JoinRound = 1, JoinBevel = 2;
    private const int WindingNonZero = 0, WindingEvenOdd = 1;
}
