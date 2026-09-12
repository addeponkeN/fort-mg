using System.Text;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui;

/// <summary>
/// A single-line editable text field: caret, selection, keyboard editing (arrows, Home/End,
/// Backspace/Delete, Ctrl+A) and scissor-clipped horizontal scrolling. The caret blinks; text
/// changes raise <see cref="TextChanged"/>. There is deliberately no clipboard (it would need a
/// dependency the engine does not have).
/// </summary>
public class TextBox : Widget
{
	private const double BlinkInterval = 0.5;

	private readonly StringBuilder _buffer = new();
	private float[] _prefixWidths = new float[1];
	private int _prefixVersion = -1;
	private int _version;
	private string _text = string.Empty;

	private int _caret;
	private int _selectionAnchor;
	private float _scroll;
	private double _blinkTimer;
	private bool _caretVisible = true;
	private bool _dragging;

	private string? _placeholder;
	private float? _fontSize;
	private Thickness _padding = new(6f, 4f);

	public TextBox()
	{
		IsFocusable = true;
	}

	public string Text
	{
		get => _text;
		set
		{
			value ??= string.Empty;
			if (_text == value)
				return;

			_buffer.Clear();
			_buffer.Append(value);
			_caret = _buffer.Length;
			_selectionAnchor = _caret;
			CommitEdit();
		}
	}

	/// <summary>Shown in place of the caret when the field is empty and unfocused.</summary>
	public string? Placeholder
	{
		get => _placeholder;
		set => _placeholder = value;
	}

	/// <summary>Maximum number of characters (0 = unlimited).</summary>
	public int MaxLength { get; set; }

	public bool ReadOnly { get; set; }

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

	public Thickness Padding
	{
		get => _padding;
		set
		{
			if (_padding.Left == value.Left && _padding.Top == value.Top &&
				_padding.Right == value.Right && _padding.Bottom == value.Bottom)
				return;

			_padding = value;
			InvalidateMeasure();
		}
	}

	public Color? Foreground { get; set; }
	public Color? BackgroundColor { get; set; }
	public Color? BorderColor { get; set; }
	public Color? CaretColor { get; set; }
	public Color? SelectionColor { get; set; }

	public int CaretIndex => _caret;
	public int SelectionStart => Math.Min(_caret, _selectionAnchor);
	public int SelectionLength => Math.Abs(_caret - _selectionAnchor);
	public bool HasSelection => SelectionLength > 0;

	public event Action<string>? TextChanged;

	public SpriteFontBase? Font => Canvas?.Resources.GetDefaultFont(FontSize ?? Theme?.DefaultFontSize ?? 16f);

	private RectF ContentRect => new(
		Bounds.X + _padding.Left,
		Bounds.Y + _padding.Top,
		MathF.Max(0, Bounds.Width - _padding.Horizontal),
		MathF.Max(0, Bounds.Height - _padding.Vertical));

	protected override Vector2 MeasureOverride(Vector2 available)
	{
		var font = Font;
		float lineHeight = font?.MeasureString("Ag").Y ?? 16f;
		float width = font != null && _buffer.Length > 0 ? font.MeasureString(_text).X : 120f;
		return new Vector2(MathF.Max(100f, width) + _padding.Horizontal, lineHeight + _padding.Vertical);
	}

	public override void Update(float deltaSeconds)
	{
		if (!IsFocused)
			return;

		_blinkTimer += deltaSeconds;
		if (_blinkTimer >= BlinkInterval)
		{
			_blinkTimer = 0;
			_caretVisible = !_caretVisible;
		}

		var font = Font;
		if (font != null)
			UpdateScroll(font);
	}

	public override void Draw(GuiRenderer renderer)
	{
		var theme = Theme;

		var background = BackgroundColor ?? theme?.Background2 ?? new Color(30, 30, 30, 255);
		renderer.DrawRect(Bounds, background);

		var border = IsFocused
			? theme?.Accent ?? new Color(90, 140, 220, 255)
			: BorderColor ?? theme?.Border ?? new Color(70, 70, 70, 255);
		renderer.DrawRectBorder(Bounds, border);

		var font = Font;
		if (font == null)
			return;

		var foreground = Foreground ?? theme?.Foreground1 ?? new Color(210, 210, 210, 255);
		var content = ContentRect;
		float lineHeight = font.MeasureString("Ag").Y;

		renderer.PushClip(content);

		if (_buffer.Length == 0 && !string.IsNullOrEmpty(_placeholder) && !IsFocused)
		{
			var placeholderColor = Color.Lerp(foreground, background, 0.55f);
			renderer.DrawText(font, _placeholder, new Vector2(content.X - _scroll, content.Y), placeholderColor);
		}
		else
		{
			if (HasSelection && !ReadOnly)
			{
				float x1 = MeasurePrefix(font, SelectionStart);
				float x2 = MeasurePrefix(font, SelectionStart + SelectionLength);
				var selectionColor = SelectionColor ?? new Color(90, 140, 220, 110);
				renderer.DrawRect(new RectF(content.X - _scroll + x1, content.Y, x2 - x1, lineHeight), selectionColor);
			}

			if (_buffer.Length > 0)
				renderer.DrawText(font, _text, new Vector2(content.X - _scroll, content.Y), foreground);

			if (IsFocused && _caretVisible && !ReadOnly)
			{
				float caretX = content.X - _scroll + MeasurePrefix(font, _caret);
				renderer.DrawRect(new RectF(caretX, content.Y, 1f, lineHeight), CaretColor ?? foreground);
			}
		}

		renderer.PopClip();
	}

	public override void OnFocusChanged(bool focused)
	{
		if (focused)
		{
			_caretVisible = true;
			_blinkTimer = 0;
		}
		else
		{
			_dragging = false;
		}
	}

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left)
			return;

		var font = Font;
		if (font == null)
			return;

		_dragging = true;
		int index = CaretIndexFromX(font, position.X - ContentRect.X + _scroll);
		_caret = index;
		_selectionAnchor = index;
		_caretVisible = true;
		_blinkTimer = 0;
	}

	protected override void OnPointerDrag(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left || !_dragging)
			return;

		var font = Font;
		if (font == null)
			return;

		_caret = CaretIndexFromX(font, position.X - ContentRect.X + _scroll);
		_caretVisible = true;
		_blinkTimer = 0;
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			_dragging = false;
	}

	protected override void OnKeyDown(Keys key, KeyModifiers modifiers)
	{
		if (ReadOnly)
			return;

		bool shift = (modifiers & KeyModifiers.Shift) != 0;
		bool ctrl = (modifiers & KeyModifiers.Control) != 0;

		switch (key)
		{
			case Keys.Left:
				MoveCaret(ctrl ? WordBoundary(_caret, -1) : _caret - 1, shift);
				break;
			case Keys.Right:
				MoveCaret(ctrl ? WordBoundary(_caret, 1) : _caret + 1, shift);
				break;
			case Keys.Home:
				MoveCaret(0, shift);
				break;
			case Keys.End:
				MoveCaret(_buffer.Length, shift);
				break;
			case Keys.A when ctrl:
				_selectionAnchor = 0;
				_caret = _buffer.Length;
				_caretVisible = true;
				_blinkTimer = 0;
				break;
			case Keys.Back:
				DeleteBackward();
				break;
			case Keys.Delete:
				DeleteForward();
				break;
		}
	}

	protected override void OnTextInput(char character)
	{
		if (ReadOnly || char.IsControl(character))
			return;

		Insert(character.ToString());
	}

	private void Insert(string text)
	{
		if (text.Length == 0)
			return;

		DeleteSelection();

		if (MaxLength > 0)
		{
			int room = MaxLength - _buffer.Length;
			if (room <= 0)
				return;
			if (text.Length > room)
				text = text.Substring(0, room);
		}

		_buffer.Insert(_caret, text);
		_caret += text.Length;
		_selectionAnchor = _caret;
		CommitEdit();
	}

	private void DeleteBackward()
	{
		if (HasSelection)
		{
			DeleteSelection();
			CommitEdit();
			return;
		}

		if (_caret == 0)
			return;

		_buffer.Remove(_caret - 1, 1);
		_caret--;
		_selectionAnchor = _caret;
		CommitEdit();
	}

	private void DeleteForward()
	{
		if (HasSelection)
		{
			DeleteSelection();
			CommitEdit();
			return;
		}

		if (_caret >= _buffer.Length)
			return;

		_buffer.Remove(_caret, 1);
		CommitEdit();
	}

	private void DeleteSelection()
	{
		if (!HasSelection)
			return;

		int start = SelectionStart;
		_buffer.Remove(start, SelectionLength);
		_caret = start;
		_selectionAnchor = start;
	}

	private void MoveCaret(int index, bool shift)
	{
		_caret = Math.Clamp(index, 0, _buffer.Length);
		if (!shift)
			_selectionAnchor = _caret;
		_caretVisible = true;
		_blinkTimer = 0;
	}

	private int WordBoundary(int index, int direction)
	{
		int i = Math.Clamp(index, 0, _buffer.Length);

		if (direction < 0)
		{
			while (i > 0 && !IsWordChar(_buffer[i - 1])) i--;
			while (i > 0 && IsWordChar(_buffer[i - 1])) i--;
		}
		else
		{
			while (i < _buffer.Length && !IsWordChar(_buffer[i])) i++;
			while (i < _buffer.Length && IsWordChar(_buffer[i])) i++;
		}

		return i;
	}

	private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

	private void CommitEdit(bool raiseChanged = true)
	{
		_version++;
		_text = _buffer.ToString();
		_caretVisible = true;
		_blinkTimer = 0;

		// A field with no explicit size grows to fit; a fixed-size field only needs a repaint.
		if (Size == null)
			InvalidateMeasure();

		if (raiseChanged)
			TextChanged?.Invoke(_text);
	}

	/// <summary>
	/// Returns the x offset of the caret at <paramref name="index"/>. Prefix widths are cached and
	/// only rebuilt after an edit, so drawing stays allocation-free per frame.
	/// </summary>
	private float MeasurePrefix(SpriteFontBase font, int index)
	{
		index = Math.Clamp(index, 0, _buffer.Length);

		if (_prefixVersion != _version || _prefixWidths.Length != _buffer.Length + 1)
		{
			if (_prefixWidths.Length != _buffer.Length + 1)
				_prefixWidths = new float[_buffer.Length + 1];

			_prefixWidths[0] = 0f;
			for (int i = 1; i <= _buffer.Length; i++)
				_prefixWidths[i] = font.MeasureString(_text.Substring(0, i)).X;

			_prefixVersion = _version;
		}

		return _prefixWidths[index];
	}

	private int CaretIndexFromX(SpriteFontBase font, float localX)
	{
		int best = 0;
		float bestDistance = float.MaxValue;

		for (int i = 0; i <= _buffer.Length; i++)
		{
			float distance = MathF.Abs(MeasurePrefix(font, i) - localX);
			if (distance < bestDistance)
			{
				bestDistance = distance;
				best = i;
			}
		}

		return best;
	}

	private void UpdateScroll(SpriteFontBase font)
	{
		float contentWidth = ContentRect.Width;
		float caretX = MeasurePrefix(font, _caret);

		if (caretX - _scroll > contentWidth)
			_scroll = caretX - contentWidth;
		else if (caretX - _scroll < 0f)
			_scroll = caretX;

		float totalWidth = MeasurePrefix(font, _buffer.Length);
		_scroll = Math.Clamp(_scroll, 0f, MathF.Max(0f, totalWidth - contentWidth));
	}
}
