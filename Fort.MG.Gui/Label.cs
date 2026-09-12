using FontStashSharp;
using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

public enum TextAlignment
{
	Start,
	Center,
	End,
}

/// <summary>
/// Draws a string with the canvas font. Lines are separated by '\n'; when <see cref="Wrap"/>
/// is set, lines are additionally wrapped to the width the label was measured with.
/// </summary>
public class Label : Widget
{
	private string _text = string.Empty;
	private float? _fontSize;
	private bool _wrap;
	private bool _linesDirty = true;
	private float _linesWidth = float.NaN;
	private float _wrapWidth = float.NaN;
	private readonly List<string> _lines = new();

	public Label()
	{
		IsHitTestVisible = false;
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

	public TextAlignment Alignment { get; set; } = TextAlignment.Start;

	public bool Wrap
	{
		get => _wrap;
		set
		{
			if (_wrap != value)
			{
				_wrap = value;
				InvalidateMeasure();
			}
		}
	}

	/// <summary>The resolved font, or null until the label is attached to a canvas with fonts loaded.</summary>
	public SpriteFontBase? Font => Canvas?.Resources.GetDefaultFont(FontSize ?? Theme?.DefaultFontSize ?? 16f);

	/// <summary>
	/// The width a wrapped label is laid out to. It is fixed at measure time so the drawn line
	/// count always matches the measured height, even if the arranged bounds differ slightly.
	/// </summary>
	private float WrapWidth => !_wrap
		? float.PositiveInfinity
		: float.IsNaN(_wrapWidth) ? Bounds.Width : _wrapWidth;

	/// <summary>The lines as laid out for the current wrap width. Do not mutate.</summary>
	public IReadOnlyList<string> Lines
	{
		get
		{
			EnsureLines(WrapWidth, Font);
			return _lines;
		}
	}

	public override void InvalidateMeasure()
	{
		_linesDirty = true;
		base.InvalidateMeasure();
	}

	protected override Vector2 MeasureOverride(Vector2 available)
	{
		var font = Font;
		if (font == null)
			return Vector2.Zero;

		float wrapWidth = _wrap ? MathF.Max(0, available.X) : float.PositiveInfinity;
		_wrapWidth = _wrap ? wrapWidth : float.NaN;

		EnsureLines(wrapWidth, font);

		float width = 0;
		for (int i = 0; i < _lines.Count; i++)
			width = MathF.Max(width, MeasureLine(font, _lines[i]));

		return new Vector2(width, font.MeasureString("Ag").Y * _lines.Count);
	}

	public override void Draw(GuiRenderer renderer)
	{
		var font = Font;
		if (font == null || _text.Length == 0)
			return;

		EnsureLines(WrapWidth, font);

		var color = Foreground ?? Theme?.Foreground1 ?? new Color(210, 210, 210, 255);
		float lineHeight = font.MeasureString("Ag").Y;

		for (int i = 0; i < _lines.Count; i++)
		{
			var line = _lines[i];
			if (line.Length == 0)
				continue;

			float lineWidth = MeasureLine(font, line);
			float x = Alignment switch
			{
				TextAlignment.Center => Bounds.X + (Bounds.Width - lineWidth) * 0.5f,
				TextAlignment.End => Bounds.Right - lineWidth,
				_ => Bounds.X,
			};

			renderer.DrawText(font, line, new Vector2(x, Bounds.Y + i * lineHeight), color);
		}
	}

	private static float MeasureLine(SpriteFontBase font, string line) =>
		line.Length == 0 ? 0 : font.MeasureString(line).X;

	private void EnsureLines(float maxWidth, SpriteFontBase? font)
	{
		if (!_linesDirty && _linesWidth == maxWidth)
			return;

		_lines.Clear();

		if (!_wrap || font == null || maxWidth <= 0 || float.IsPositiveInfinity(maxWidth))
			SplitExplicitLines();
		else
			WrapLines(font, maxWidth);

		_linesDirty = false;
		_linesWidth = maxWidth;
	}

	private void SplitExplicitLines()
	{
		int start = 0;
		for (int i = 0; i < _text.Length; i++)
		{
			if (_text[i] != '\n')
				continue;

			_lines.Add(_text.Substring(start, i - start));
			start = i + 1;
		}

		_lines.Add(_text.Substring(start));
	}

	private void WrapLines(SpriteFontBase font, float maxWidth)
	{
		var current = new System.Text.StringBuilder();

		int index = 0;
		while (index < _text.Length)
		{
			char c = _text[index];

			if (c == '\n')
			{
				_lines.Add(current.ToString().TrimEnd());
				current.Clear();
				index++;
				continue;
			}

			int wordStart = index;
			while (index < _text.Length && _text[index] != ' ' && _text[index] != '\n')
				index++;

			string word = _text.Substring(wordStart, index - wordStart);

			// Collapse a run of spaces; the single separator is added with the next appended word.
			while (index < _text.Length && _text[index] == ' ')
				index++;

			if (current.Length == 0)
			{
				current.Append(word);
			}
			else
			{
				string candidate = string.Concat(current.ToString(), " ", word);
				if (font.MeasureString(candidate).X > maxWidth)
				{
					_lines.Add(current.ToString());
					current.Clear().Append(word);
				}
				else
				{
					current.Clear().Append(candidate);
				}
			}
		}

		_lines.Add(current.ToString().TrimEnd());
	}
}
