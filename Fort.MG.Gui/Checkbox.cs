using FontStashSharp;
using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// A toggle: a box with an optional label to its right. Clicking it, or pressing Enter/Space
/// while focused, flips <see cref="IsChecked"/> and raises <see cref="CheckedChanged"/>.
/// </summary>
public class Checkbox : Widget
{
	private bool _isChecked;
	private string? _text;
	private float? _fontSize;
	private float _boxSize = 18f;
	private float _spacing = 6f;

	public Checkbox()
	{
		IsFocusable = true;
	}

	public bool IsChecked
	{
		get => _isChecked;
		set
		{
			if (_isChecked == value)
				return;

			_isChecked = value;
			CheckedChanged?.Invoke(value);
		}
	}

	public string? Text
	{
		get => _text;
		set
		{
			if (_text != value)
			{
				_text = value;
				InvalidateMeasure();
			}
		}
	}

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

	public float BoxSize
	{
		get => _boxSize;
		set
		{
			if (_boxSize != value)
			{
				_boxSize = value;
				InvalidateMeasure();
			}
		}
	}

	public float Spacing
	{
		get => _spacing;
		set
		{
			if (_spacing != value)
			{
				_spacing = value;
				InvalidateMeasure();
			}
		}
	}

	public Color? Foreground { get; set; }
	public Color? BoxColor { get; set; }
	public Color? CheckColor { get; set; }
	public Color? BorderColor { get; set; }

	public bool IsHovered { get; private set; }

	public event Action<bool>? CheckedChanged;

	public SpriteFontBase? Font => Canvas?.Resources.GetDefaultFont(FontSize ?? Theme?.DefaultFontSize ?? 16f);

	protected override Vector2 MeasureOverride(Vector2 available)
	{
		float width = _boxSize;
		float height = _boxSize;

		var font = Font;
		if (font != null && !string.IsNullOrEmpty(_text))
		{
			var size = font.MeasureString(_text);
			width += _spacing + size.X;
			height = MathF.Max(height, size.Y);
		}

		return new Vector2(width, height);
	}

	public override void Draw(GuiRenderer renderer)
	{
		var theme = Theme;

		float boxSize = MathF.Max(0f, MathF.Min(_boxSize, MathF.Min(Bounds.Width, Bounds.Height)));
		float boxY = Bounds.Y + (Bounds.Height - boxSize) * 0.5f;
		var box = new RectF(Bounds.X, boxY, boxSize, boxSize);

		var boxColor = BoxColor ?? theme?.Background2 ?? new Color(30, 30, 30, 255);
		if (IsHovered)
			boxColor = Color.Lerp(boxColor, Color.White, 0.08f);

		renderer.DrawRect(box, boxColor);

		var borderColor = IsFocused
			? theme?.Accent ?? new Color(90, 140, 220, 255)
			: BorderColor ?? theme?.Border ?? new Color(70, 70, 70, 255);
		renderer.DrawRectBorder(box, borderColor);

		if (_isChecked && boxSize > 0f)
		{
			var checkColor = CheckColor ?? theme?.Accent ?? new Color(90, 140, 220, 255);
			float thickness = MathF.Max(1.5f, boxSize * 0.12f);
			var p0 = new Vector2(box.X + box.Width * 0.22f, box.Y + box.Height * 0.52f);
			var p1 = new Vector2(box.X + box.Width * 0.42f, box.Y + box.Height * 0.74f);
			var p2 = new Vector2(box.X + box.Width * 0.78f, box.Y + box.Height * 0.26f);
			renderer.DrawLine(p0, p1, checkColor, thickness);
			renderer.DrawLine(p1, p2, checkColor, thickness);
		}

		var font = Font;
		if (font != null && !string.IsNullOrEmpty(_text))
		{
			var size = font.MeasureString(_text);
			var color = Foreground ?? theme?.Foreground1 ?? new Color(210, 210, 210, 255);
			renderer.DrawText(font, _text, new Vector2(box.Right + _spacing, Bounds.Y + (Bounds.Height - size.Y) * 0.5f), color);
		}
	}

	protected override void OnPointerEnter() => IsHovered = true;

	protected override void OnPointerLeave() => IsHovered = false;

	protected override void OnClick(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left)
			return;

		IsChecked = !IsChecked;
		base.OnClick(button, position);
	}

	/// <summary>Enter/Space while focused toggles the checkbox.</summary>
	public override void Activate() => IsChecked = !IsChecked;
}
