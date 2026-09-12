using FontStashSharp;
using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// A draggable, closable panel with a title bar. Content is laid out below the title bar;
/// dragging the bar moves the window and pressing it brings the window to the front of its
/// siblings so it draws and hit-tests on top.
/// </summary>
public class Window : Container
{
	private string _title = "Window";
	private float? _fontSize;
	private float _titleBarHeight = 26f;
	private bool _dragging;
	private Vector2 _dragOffset;

	public Window()
	{
		Background = Flat.Instance;
		BackgroundColor = new Color(40, 40, 40, 255);
		BorderColor = new Color(70, 70, 70, 255);
		IsFocusable = true;
		Padding = new Thickness(6f);
		Size = new Vector2(300f, 180f);
	}

	public string Title
	{
		get => _title;
		set
		{
			value ??= string.Empty;
			if (_title != value)
			{
				_title = value;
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

	public float TitleBarHeight
	{
		get => _titleBarHeight;
		set
		{
			if (_titleBarHeight != value)
			{
				_titleBarHeight = value;
				InvalidateMeasure();
			}
		}
	}

	public bool CanDrag { get; set; } = true;
	public bool CanClose { get; set; } = true;

	public Color? TitleBarColor { get; set; }
	public Color? TitleColor { get; set; }

	public event Action? Closed;

	public SpriteFontBase? Font => Canvas?.Resources.GetDefaultFont(FontSize ?? Theme?.DefaultFontSize ?? 16f);

	/// <summary>Content sits below the padding and the title bar.</summary>
	public override Thickness ContentPadding =>
		new(Padding.Left, Padding.Top + _titleBarHeight, Padding.Right, Padding.Bottom);

	private RectF TitleBarRect =>
		new(Bounds.X, Bounds.Y, Bounds.Width, MathF.Min(_titleBarHeight, Bounds.Height));

	private RectF CloseButtonRect
	{
		get
		{
			float barHeight = MathF.Min(_titleBarHeight, Bounds.Height);
			float size = MathF.Max(8f, barHeight - 12f);
			float y = Bounds.Y + (barHeight - size) * 0.5f;
			float x = Bounds.Right - size - 6f;
			return new RectF(x, y, size, size);
		}
	}

	public override void Draw(GuiRenderer renderer)
	{
		DrawBackground(renderer);
		DrawTitleBar(renderer);
		DrawChildren(renderer);
	}

	private void DrawTitleBar(GuiRenderer renderer)
	{
		var theme = Theme;
		var bar = TitleBarRect;
		if (bar.Height <= 0f)
			return;

		var color = TitleBarColor ?? theme?.Background1 ?? new Color(40, 40, 40, 255);
		if (IsFocused)
			color = Color.Lerp(color, theme?.Accent ?? new Color(90, 140, 220, 255), 0.3f);

		renderer.DrawRect(bar, color);
		renderer.DrawRect(new RectF(bar.X, bar.Bottom - 1f, bar.Width, 1f), theme?.Border ?? new Color(70, 70, 70, 255));

		var font = Font;
		if (font != null && _title.Length > 0)
		{
			var size = font.MeasureString(_title);
			var titleColor = TitleColor ?? theme?.Foreground1 ?? new Color(210, 210, 210, 255);
			float textX = bar.X + 6f;
			float textWidth = bar.Width - 12f - (CanClose ? CloseButtonRect.Width + 6f : 0f);

			renderer.PushClip(new RectF(textX, bar.Y, MathF.Max(0f, textWidth), bar.Height));
			renderer.DrawText(font, _title, new Vector2(textX, bar.Y + (bar.Height - size.Y) * 0.5f), titleColor);
			renderer.PopClip();
		}

		if (CanClose)
		{
			var close = CloseButtonRect;
			var glyphColor = theme?.Foreground2 ?? new Color(180, 180, 180, 255);
			float inset = close.Width * 0.28f;
			renderer.DrawLine(
				new Vector2(close.X + inset, close.Y + inset),
				new Vector2(close.Right - inset, close.Bottom - inset),
				glyphColor,
				2f);
			renderer.DrawLine(
				new Vector2(close.Right - inset, close.Y + inset),
				new Vector2(close.X + inset, close.Bottom - inset),
				glyphColor,
				2f);
		}
	}

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left)
			return;

		BringToFront();

		if (CanClose && CloseButtonRect.Contains(position))
		{
			Closed?.Invoke();
			return;
		}

		if (CanDrag && TitleBarRect.Contains(position))
		{
			_dragging = true;
			_dragOffset = position - Bounds.Position;
		}
	}

	protected override void OnPointerDrag(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left || !_dragging)
			return;

		Position = position - _dragOffset;
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			_dragging = false;
	}

	/// <summary>Moves this window to the end of its parent's children so it draws and hit-tests on top.</summary>
	public void BringToFront()
	{
		var parent = Parent;
		if (parent == null)
			return;

		var siblings = parent.Children;
		int index = siblings.IndexOf(this);
		if (index < 0 || index == siblings.Count - 1)
			return;

		siblings.RemoveAt(index);
		siblings.Add(this);
	}
}
