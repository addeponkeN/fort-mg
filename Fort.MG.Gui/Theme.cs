using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// Resolved look-and-feel values. Owned by <see cref="Canvas"/>; widgets read values
/// through <see cref="Widget.Theme"/> and may override them per instance.
/// </summary>
public class Theme
{
	public Color Background1 { get; set; } = new(40, 40, 40, 255);
	public Color Background2 { get; set; } = new(30, 30, 30, 255);
	public Color Foreground1 { get; set; } = new(210, 210, 210, 255);
	public Color Foreground2 { get; set; } = new(180, 180, 180, 255);
	public Color Accent { get; set; } = new(90, 140, 220, 255);
	public Color Border { get; set; } = new(70, 70, 70, 255);
	public Color HoverTint { get; set; } = new Color(255, 255, 255, 16);
	public Color PressTint { get; set; } = new Color(0, 0, 0, 16);

	public float DefaultFontSize { get; set; } = 16f;
}
