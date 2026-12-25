using Godot;

namespace Lily.Visuals;

/// <summary>莉莉地图画笔样式：黑-红-紫-白四段 Oklab 三次插值渐变，保留原版柔边遮罩纹理并适度加宽以消除半分辨率锯齿。</summary>
public static class LilyMapBrushVisual
{
    public const float LineWidth = 6f;

    private static Gradient? _gradient;

    public static Gradient BrushGradient => _gradient ??= new Gradient
    {
        Offsets = [0f, 0.32f, 0.66f, 1f],
        Colors = [new("0B060D"), new("C81E37"), new("7C32C4"), new("FFFFFF")],
        InterpolationMode = Gradient.InterpolationModeEnum.Cubic,
        InterpolationColorSpace = Gradient.ColorSpace.Oklab,
    };

    public static void Style(Line2D line)
    {
        if (!GodotObject.IsInstanceValid(line))
        {
            return;
        }

        // 保留原版 line_draw 材质与 trail2 灰度柔边纹理以维持半分辨率下的顺滑边缘；
        // 将 DefaultColor 置白，避免将 Gradient 乘暗。橡皮擦材质由游戏保留。
        line.Gradient = BrushGradient;
        line.DefaultColor = Colors.White;
        line.Width = LineWidth;
        line.Antialiased = true;
    }
}
