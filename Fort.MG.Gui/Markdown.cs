using System.Text;
using FontStashSharp;
using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// The named colors usable in <see cref="MarkdownLabel"/> markup: <c>&lt;red&gt;text&lt;/red&gt;</c>.
/// Names are case-insensitive and the registry is global (it is theming data, not per-widget state).
/// </summary>
public static class MarkdownColors
{
	private static readonly Dictionary<string, Color> Colors = new(StringComparer.OrdinalIgnoreCase)
	{
		["red"] = Color.IndianRed,
		["green"] = Color.ForestGreen,
		["blue"] = Color.CornflowerBlue,
		["yellow"] = Color.Goldenrod,
		["purple"] = Color.Purple,
		["orange"] = Color.Orange,
		["gray"] = Color.Gray,
		["white"] = Color.White,
		["black"] = Color.Black,
	};

	/// <summary>Returned by <see cref="Get"/> for an unregistered name.</summary>
	public static Color Default { get; set; } = Color.White;

	/// <summary>The registered names and colors.</summary>
	public static IEnumerable<KeyValuePair<string, Color>> Entries => Colors;

	public static bool TryGet(string name, out Color color) => Colors.TryGetValue(name, out color);

	public static Color Get(string name) => Colors.TryGetValue(name, out var color) ? color : Default;

	public static void Set(string name, Color color) => Colors[name] = color;

	public static bool Remove(string name) => Colors.Remove(name);
}

/// <summary>
/// Draws text with inline named-color markup: <c>plain &lt;red&gt;warning&lt;/red&gt; plain</c>.
/// A tag stays in effect until it is closed with <c>&lt;/&gt;</c> (or <c>&lt;/name&gt;</c>) or the line
/// ends; an unrecognized tag is literal text. <c>'\n'</c> always starts a new line and <see cref="Wrap"/>
/// additionally wraps to the width the label was measured with.
///
/// Only color is expressible: the engine ships no bold/italic font, so <c>**</c> and <c>_</c> markers
/// are deliberately left as literal text rather than being silently dropped.
/// </summary>
public sealed class MarkdownLabel : Widget
{
	private sealed class Run
	{
		public readonly string Text;
		public readonly float Width;
		public readonly Color? Color;

		public Run(string text, float width, Color? color)
		{
			Text = text;
			Width = width;
			Color = color;
		}
	}

	private sealed class Line
	{
		public readonly List<Run> Runs = new();
		public float Width;
	}

	private readonly List<Line> _lines = new();
	private readonly List<(int Start, int Length)> _spans = new();

	private string _text = string.Empty;
	private string _plain = string.Empty;
	private Color?[] _colors = [];
	private float? _fontSize;
	private bool _wrap;
	private bool _linesDirty = true;
	private float _linesWidth = float.NaN;
	private float _wrapWidth = float.NaN;

	public MarkdownLabel()
	{
		IsHitTestVisible = false;
	}

	/// <summary>The markup text. Parsed on assignment; the drawn text is <see cref="PlainText"/>.</summary>
	public string Text
	{
		get => _text;
		set
		{
			value ??= string.Empty;
			if (_text == value)
				return;

			_text = value;
			Parse();
			InvalidateMeasure();
		}
	}

	/// <summary>Color of the text that carries no markup.</summary>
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

	/// <summary>The text as drawn, with the color tags stripped.</summary>
	public string PlainText => _plain;

	public SpriteFontBase? Font => Canvas?.Resources.GetDefaultFont(FontSize ?? Theme?.DefaultFontSize ?? 16f);

	/// <summary>
	/// The width a wrapped label is laid out to, fixed at measure time so the drawn line count always
	/// matches the measured height.
	/// </summary>
	private float WrapWidth => !_wrap
		? float.PositiveInfinity
		: float.IsNaN(_wrapWidth) ? Bounds.Width : _wrapWidth;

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

		float wrapWidth = _wrap ? MathF.Max(0f, available.X) : float.PositiveInfinity;
		_wrapWidth = _wrap ? wrapWidth : float.NaN;

		BuildLines(font, wrapWidth);

		float width = 0;
		for (int i = 0; i < _lines.Count; i++)
			width = MathF.Max(width, _lines[i].Width);

		return new Vector2(width, font.MeasureString("Ag").Y * _lines.Count);
	}

	public override void Draw(GuiRenderer renderer)
	{
		var font = Font;
		if (font == null || _plain.Length == 0)
			return;

		BuildLines(font, WrapWidth);

		var defaultColor = Foreground ?? Theme?.Foreground1 ?? new Color(210, 210, 210, 255);
		float lineHeight = font.MeasureString("Ag").Y;

		for (int i = 0; i < _lines.Count; i++)
		{
			var line = _lines[i];
			if (line.Runs.Count == 0)
				continue;

			float x = Alignment switch
			{
				TextAlignment.Center => Bounds.X + (Bounds.Width - line.Width) * 0.5f,
				TextAlignment.End => Bounds.Right - line.Width,
				_ => Bounds.X,
			};
			float y = Bounds.Y + i * lineHeight;

			for (int r = 0; r < line.Runs.Count; r++)
			{
				var run = line.Runs[r];
				renderer.DrawText(font, run.Text, new Vector2(x, y), run.Color ?? defaultColor);
				x += run.Width;
			}
		}
	}

	/// <summary>Splits <see cref="Text"/> into the drawn text plus a color per drawn character.</summary>
	private void Parse()
	{
		var plain = new StringBuilder(_text.Length);
		var colors = new List<Color?>(_text.Length);
		Color? current = null;

		int index = 0;
		while (index < _text.Length)
		{
			char c = _text[index];

			if (c == '<')
			{
				int close = _text.IndexOf('>', index + 1);
				if (close > index + 1)
				{
					string tag = _text.Substring(index + 1, close - index - 1);

					// A closing tag ends the current colour; "</>" always counts, "</name>" only when
					// the name is a registered colour (so an unknown tag stays literal text).
					bool isClose = tag == "/" || (tag[0] == '/' && MarkdownColors.TryGet(tag.Substring(1), out _));

					if (isClose)
					{
						current = null;
						index = close + 1;
						continue;
					}

					if (MarkdownColors.TryGet(tag, out var color))
					{
						current = color;
						index = close + 1;
						continue;
					}
				}
			}

			plain.Append(c);
			colors.Add(current);
			index++;
		}

		_plain = plain.ToString();
		_colors = colors.ToArray();
		_linesDirty = true;
	}

	private void BuildLines(SpriteFontBase font, float wrapWidth)
	{
		if (!_linesDirty && _linesWidth == wrapWidth)
			return;

		_spans.Clear();

		if (!_wrap || wrapWidth <= 0f || float.IsPositiveInfinity(wrapWidth))
			SplitLines();
		else
			WrapLines(font, wrapWidth);

		_lines.Clear();
		for (int i = 0; i < _spans.Count; i++)
			_lines.Add(BuildLine(font, _spans[i]));

		_linesDirty = false;
		_linesWidth = wrapWidth;
	}

	private Line BuildLine(SpriteFontBase font, (int Start, int Length) span)
	{
		var line = new Line();

		int end = span.Start + span.Length;
		int runStart = span.Start;
		Color? runColor = span.Length > 0 ? _colors[span.Start] : null;

		// One run per stretch of same-colored characters; the substrings are cached, never rebuilt per frame.
		for (int i = span.Start + 1; i <= end; i++)
		{
			if (i < end && _colors[i] == runColor)
				continue;

			AddRun(line, font, runStart, i - runStart, runColor);
			runStart = i;

			if (i < end)
				runColor = _colors[i];
		}

		return line;
	}

	private void AddRun(Line line, SpriteFontBase font, int start, int length, Color? color)
	{
		if (length <= 0)
			return;

		string text = _plain.Substring(start, length);
		float width = font.MeasureString(text).X;

		line.Runs.Add(new Run(text, width, color));
		line.Width += width;
	}

	private void SplitLines()
	{
		int start = 0;
		for (int i = 0; i < _plain.Length; i++)
		{
			if (_plain[i] != '\n')
				continue;

			_spans.Add((start, i - start));
			start = i + 1;
		}

		_spans.Add((start, _plain.Length - start));
	}

	/// <summary>
	/// Greedy word wrap that keeps every line a range of the plain text, so the per-character colors
	/// stay aligned with what is drawn.
	/// </summary>
	private void WrapLines(SpriteFontBase font, float maxWidth)
	{
		int length = _plain.Length;
		int lineStart = 0;
		int index = 0;

		while (index < length)
		{
			if (_plain[index] == '\n')
			{
				_spans.Add((lineStart, TrimEnd(lineStart, index)));
				index++;
				lineStart = index;
				continue;
			}

			int wordStart = index;
			while (index < length && _plain[index] != ' ' && _plain[index] != '\n')
				index++;

			int wordEnd = index;
			while (index < length && _plain[index] == ' ')
				index++;

			// The line so far is full: break before this word, unless it is the line's only word.
			if (wordStart > lineStart && Measure(font, lineStart, wordEnd) > maxWidth)
			{
				_spans.Add((lineStart, TrimEnd(lineStart, wordStart)));
				lineStart = wordStart;
			}
		}

		_spans.Add((lineStart, TrimEnd(lineStart, length)));
	}

	private int TrimEnd(int start, int end)
	{
		while (end > start && _plain[end - 1] == ' ')
			end--;

		return end - start;
	}

	private float Measure(SpriteFontBase font, int start, int end) =>
		end <= start ? 0f : font.MeasureString(_plain.Substring(start, end - start)).X;
}
