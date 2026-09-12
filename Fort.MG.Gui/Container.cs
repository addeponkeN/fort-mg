using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// A <see cref="Panel"/> that paints a surface behind its children: an optional
/// <see cref="Background"/> fill and an optional border. This is the building block for
/// anything that owns a visible area (buttons, windows, popups, list boxes).
/// </summary>
public class Container : Panel
{
	/// <summary>Background drawable. When null nothing is painted unless <see cref="BackgroundColor"/> is set.</summary>
	public Background? Background { get; set; }

	public Color? BackgroundColor { get; set; }
	public Color? BorderColor { get; set; }
	public float BorderThickness { get; set; } = 1f;

	/// <summary>Background color for the current state. Overridden by stateful widgets (hover/press).</summary>
	protected virtual Color ResolveBackgroundColor() =>
		BackgroundColor ?? Theme?.Background1 ?? new Color(40, 40, 40, 255);

	protected virtual Color ResolveBorderColor() =>
		BorderColor ?? Theme?.Border ?? new Color(70, 70, 70, 255);

	public override void Draw(GuiRenderer renderer)
	{
		DrawBackground(renderer);
		base.Draw(renderer);
	}

	protected void DrawBackground(GuiRenderer renderer)
	{
		var color = ResolveBackgroundColor();

		if (Background != null)
			Background.Draw(renderer, Bounds, color);
		else if (BackgroundColor.HasValue)
			renderer.DrawRect(Bounds, color);

		if (BorderColor.HasValue && BorderThickness > 0)
			renderer.DrawRectBorder(Bounds, ResolveBorderColor(), BorderThickness);
	}
}
