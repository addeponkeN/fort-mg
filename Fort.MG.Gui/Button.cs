using FontStashSharp;
using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// A clickable surface with optional text. Pointer state (hover/press) drives the
/// background color, and Enter/Space activate it while focused. Children are laid out
/// inside the content area and drawn beneath <see cref="Text"/>.
/// </summary>
public class Button : Container
{
	private string _text = string.Empty;
	private float? _fontSize;

	public Button()
	{
		IsFocusable = true;
		Padding = new Thickness(10, 6);
		Background = Flat.Instance;
	}

	public string Text
	{
		get => _text;
		set
		{
			value ??= string.Empty;
			if (_text != value)
			{
				_text = value;
				InvalidateMeasure();
			}
		}
	}

	public Color? Foreground { get; set; }

	public float? FontSize
	{
		get => _fontSize;
		set
		{
			if (_fontSize != value)
			{
				_fontSize = value;
				InvalidateMeasure();
			}
		}
	}

	public TextAlignment TextAlignment { get; set; } = TextAlignment.Center;

	public Color? HoverBackgroundColor { get; set; }
	public Color? PressedBackgroundColor { get; set; }

	public bool IsHovered { get; private set; }
	public bool IsPressed { get; private set; }

	public SpriteFontBase? Font => Canvas?.Resources.GetDefaultFont(FontSize ?? Theme?.DefaultFontSize ?? 16f);

	protected override Color ResolveBackgroundColor()
	{
		var color = base.ResolveBackgroundColor();

		if (IsPressed)
			return PressedBackgroundColor ?? Theme?.Background2 ?? color;

		if (IsHovered)
			return HoverBackgroundColor ?? Color.Lerp(color, Color.White, 0.08f);

		return color;
	}

	protected override Vector2 MeasureOverride(Vector2 available)
	{
		var content = new Vector2(
			MathF.Max(0, available.X - Padding.Horizontal),
			MathF.Max(0, available.Y - Padding.Vertical));

		float width = 0;
		float height = 0;

		var font = Font;
		if (font != null && _text.Length > 0)
		{
			var size = font.MeasureString(_text);
			width = MathF.Max(width, size.X);
			height = MathF.Max(height, size.Y);
		}

		for (int i = 0; i < Children.Count; i++)
		{
			var child = Children[i];
			if (!child.IsVisible)
				continue;

			child.Measure(content);
			width = MathF.Max(width, child.DesiredSize.X);
			height = MathF.Max(height, child.DesiredSize.Y);
		}

		return new Vector2(width + Padding.Horizontal, height + Padding.Vertical);
	}

	public override void Draw(GuiRenderer renderer)
	{
		base.Draw(renderer);

		var font = Font;
		if (font == null || _text.Length == 0)
			return;

		var content = ContentBounds;
		var textSize = font.MeasureString(_text);
		float x = TextAlignment switch
		{
			TextAlignment.Center => content.X + (content.Width - textSize.X) * 0.5f,
			TextAlignment.End => content.Right - textSize.X,
			_ => content.X,
		};

		var position = new Vector2(x, content.Y + (content.Height - textSize.Y) * 0.5f);
		renderer.DrawText(font, _text, position, Foreground ?? Theme?.Foreground1 ?? new Color(210, 210, 210, 255));

		if (IsFocused)
			renderer.DrawRectBorder(Bounds, Theme?.Accent ?? new Color(90, 140, 220, 255), BorderThickness);
	}

	protected override void OnPointerEnter() => IsHovered = true;

	protected override void OnPointerLeave()
	{
		IsHovered = false;
		IsPressed = false;
	}

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			IsPressed = true;
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			IsPressed = false;
	}

	/// <summary>Enter/Space while focused raises <see cref="Widget.Clicked"/>.</summary>
	public override void Activate() => RaiseClicked();
}
