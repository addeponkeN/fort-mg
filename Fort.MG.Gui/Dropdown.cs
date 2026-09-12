using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui;

/// <summary>
/// A button that opens a popup list of strings and reports the chosen one through
/// <see cref="SelectionChanged"/>.
///
/// The popup is hosted by <see cref="Canvas.Overlay"/>, so it draws and hit-tests above the rest of
/// the UI — including widgets drawn after the dropdown. Clicking the button (or Enter/Space while
/// focused) opens it; clicking an entry, Enter, Escape or a press anywhere else closes it. A list
/// longer than <see cref="MaxVisibleItems"/> is capped and scrolled with the wheel or the arrow keys.
/// </summary>
public class Dropdown : Container
{
	private const float CaretWidth = 5f;
	private const float MinWidth = 120f;

	private DropdownPopup? _popup;
	private string? _selectedItem;
	private int _selectedIndex = -1;
	private int _highlightedIndex = -1;
	private float? _fontSize;
	private float _popupWidth = float.NaN;
	private bool _isOpen;
	private bool _isHovered;
	private bool _isPressed;

	public Dropdown()
	{
		IsFocusable = true;
		Padding = new Thickness(8f, 4f);
		Background = Flat.Instance;
	}

	/// <summary>The entries. Fill them through <see cref="SetItems"/> so the dropdown re-measures.</summary>
	public List<string> Items { get; } = new();

	/// <summary>Shown when nothing is selected.</summary>
	public string? Placeholder { get; set; } = "Select...";

	/// <summary>Rows an open popup shows before it starts scrolling.</summary>
	public int MaxVisibleItems { get; set; } = 8;

	public Color? Foreground { get; set; }
	public Color? HoverBackgroundColor { get; set; }
	public Color? PressedBackgroundColor { get; set; }

	/// <summary>The current selection, or null. Setting it raises <see cref="SelectionChanged"/>.</summary>
	public string? SelectedItem
	{
		get => _selectedItem;
		set
		{
			if (_selectedItem == value)
				return;

			_selectedItem = value;
			_selectedIndex = value == null ? -1 : Items.IndexOf(value);
			Close();
			SelectionChanged?.Invoke(_selectedItem);
		}
	}

	/// <summary>Index of the current selection, or -1. Setting it raises <see cref="SelectionChanged"/>.</summary>
	public int SelectedIndex
	{
		get => _selectedIndex;
		set
		{
			int clamped = Math.Clamp(value, -1, Items.Count - 1);
			if (clamped == _selectedIndex)
				return;

			_selectedIndex = clamped;
			_selectedItem = clamped >= 0 ? Items[clamped] : null;
			Close();
			SelectionChanged?.Invoke(_selectedItem);
		}
	}

	public bool IsOpen => _isOpen;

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

	/// <summary>Raised with the newly selected entry (null when the selection is cleared).</summary>
	public event Action<string?>? SelectionChanged;

	public SpriteFontBase? Font => Canvas?.Resources.GetDefaultFont(FontSize ?? Theme?.DefaultFontSize ?? 16f);

	/// <summary>Replaces the entries, re-measures the dropdown and closes an open popup.</summary>
	public void SetItems(IEnumerable<string> items)
	{
		ArgumentNullException.ThrowIfNull(items);

		Items.Clear();
		Items.AddRange(items);

		_popupWidth = float.NaN; // the popup re-sizes itself against the button width
		Close();
		InvalidateMeasure();
		_popup?.InvalidateMeasure();
	}

	/// <summary>
	/// Opens the popup, positions it and takes keyboard focus for it, so Escape and the arrow keys work
	/// even when it was opened programmatically instead of by clicking the button. A no-op without a
	/// canvas to host the popup.
	/// </summary>
	public void Open()
	{
		if (_isOpen || Items.Count == 0 || Canvas is not { } canvas)
			return;

		_popup ??= new DropdownPopup(this);
		_popup.Host(canvas);

		_isOpen = true;
		_highlightedIndex = Math.Max(0, _selectedIndex);
		_popup.EnsureHighlightVisible();
		SyncPopupPosition();
		canvas.Focus.SetFocus(this);
	}

	public void Close()
	{
		if (!_isOpen)
			return;

		_isOpen = false;
		_popup?.Unhost();
	}

	public void Toggle()
	{
		if (_isOpen)
			Close();
		else
			Open();
	}

	/// <summary>Enter/Space while focused: opens the popup, or commits the highlighted entry.</summary>
	public override void Activate()
	{
		if (!_isOpen)
		{
			Open();
			return;
		}

		if (_highlightedIndex >= 0 && _highlightedIndex < Items.Count)
			SelectIndex(_highlightedIndex);
		else
			Close();
	}

	public override void Update(float deltaSeconds)
	{
		if (!_isOpen)
			return;

		if (Canvas?.Router is not { } router)
		{
			Close();
			return;
		}

		// A press anywhere but the button or its popup dismisses the dropdown.
		if (router.PointerPressed &&
			!Bounds.Contains(router.PointerPosition) &&
			!(_popup?.Bounds.Contains(router.PointerPosition) ?? false))
		{
			Close();
			return;
		}

		SyncPopupPosition();
	}

	/// <summary>A dropdown that leaves the tree takes its overlay popup with it.</summary>
	public override void RemovedFromTree() => Close();

	public override void Draw(GuiRenderer renderer)
	{
		base.Draw(renderer);

		var theme = Theme;
		var accent = theme?.Accent ?? new Color(90, 140, 220, 255);
		var content = ContentBounds;

		var font = Font;
		if (font != null)
		{
			var text = _selectedItem ?? Placeholder ?? string.Empty;
			if (text.Length > 0)
			{
				var color = _selectedItem != null
					? Foreground ?? theme?.Foreground1 ?? new Color(210, 210, 210, 255)
					: theme?.Foreground2 ?? new Color(180, 180, 180, 255);

				var size = font.MeasureString(text);
				renderer.PushClip(content);
				renderer.DrawText(font, text, new Vector2(content.X, content.Y + (content.Height - size.Y) * 0.5f), color);
				renderer.PopClip();
			}
		}

		DrawCaret(renderer, content, theme?.Foreground2 ?? new Color(180, 180, 180, 255));

		if (IsFocused || _isOpen)
			renderer.DrawRectBorder(Bounds, accent, BorderThickness);
	}

	protected override Vector2 MeasureOverride(Vector2 available)
	{
		var font = Font;
		float lineHeight = font?.MeasureString("Ag").Y ?? 16f;
		float width = MinWidth;

		if (font != null)
		{
			var text = _selectedItem ?? Placeholder ?? string.Empty;
			if (text.Length > 0)
				width = MathF.Max(width, font.MeasureString(text).X + CaretWidth * 2f);
		}

		return new Vector2(width + Padding.Horizontal, lineHeight + Padding.Vertical);
	}

	protected override Color ResolveBackgroundColor()
	{
		var color = base.ResolveBackgroundColor();

		if (_isPressed)
			return PressedBackgroundColor ?? Theme?.Background2 ?? color;

		if (_isHovered)
			return HoverBackgroundColor ?? Color.Lerp(color, Color.White, 0.08f);

		return color;
	}

	protected override void ArrangeOverride(RectF final)
	{
		base.ArrangeOverride(final);

		// The popup sizes itself from the button's width, so a resized button must re-measure it.
		if (_popup != null && _popupWidth != final.Width)
		{
			_popupWidth = final.Width;
			_popup.InvalidateMeasure();
		}
	}

	protected override void OnPointerEnter() => _isHovered = true;

	protected override void OnPointerLeave()
	{
		_isHovered = false;
		_isPressed = false;
	}

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			_isPressed = true;
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			_isPressed = false;
	}

	protected override void OnClick(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left)
			return;

		Toggle();
		base.OnClick(button, position);
	}

	protected override void OnKeyDown(Keys key, KeyModifiers modifiers)
	{
		if (!_isOpen)
			return;

		switch (key)
		{
			case Keys.Escape:
				Close();
				break;
			case Keys.Down:
				MoveHighlight(1);
				break;
			case Keys.Up:
				MoveHighlight(-1);
				break;
		}
	}

	private void MoveHighlight(int direction)
	{
		if (Items.Count == 0)
			return;

		int index = _highlightedIndex < 0
			? (direction > 0 ? 0 : Items.Count - 1)
			: _highlightedIndex + direction;

		_highlightedIndex = Math.Clamp(index, 0, Items.Count - 1);
		_popup?.EnsureHighlightVisible();
	}

	private void SyncPopupPosition()
	{
		if (_popup is not { } popup)
			return;

		// DesiredSize comes from the overlay's measure pass; the flip is a frame late on first open.
		float height = popup.DesiredSize.Y;
		float y = Bounds.Bottom + 2f;

		float canvasHeight = Canvas?.VirtualHeight ?? 0f;
		if (canvasHeight > 0f && y + height > canvasHeight)
			y = MathF.Max(0f, Bounds.Y - height - 2f);

		popup.Position = new Vector2(Bounds.X, y);
	}

	private void SelectIndex(int index)
	{
		if (index >= 0 && index < Items.Count)
			SelectedIndex = index;
	}

	/// <summary>Moves the popup's highlight; -1 (pointer away) keeps the last one so Enter still commits.</summary>
	private void Highlight(int index)
	{
		if (index >= 0 && index < Items.Count)
			_highlightedIndex = index;
	}

	private void DrawCaret(GuiRenderer renderer, RectF content, Color color)
	{
		float half = CaretWidth * 0.5f;
		float centerX = content.Right - half;
		float centerY = content.Y + content.Height * 0.5f;
		float dy = _isOpen ? -half * 0.6f : half * 0.6f;

		renderer.DrawLine(new Vector2(centerX - half, centerY - dy), new Vector2(centerX, centerY + dy), color, 1.5f);
		renderer.DrawLine(new Vector2(centerX, centerY + dy), new Vector2(centerX + half, centerY - dy), color, 1.5f);
	}

	/// <summary>
	/// The dropdown's entry list. It lives in the canvas overlay rather than among the dropdown's
	/// children, which is what gives it the top z-order; its rows are read straight from the owner, so
	/// opening a popup allocates nothing.
	/// </summary>
	private sealed class DropdownPopup : Container
	{
		private const float RowPadding = 4f;
		private const float ScrollIndicatorWidth = 3f;

		private readonly Dropdown _owner;
		private int _firstRow;

		public DropdownPopup(Dropdown owner)
		{
			_owner = owner;
			Background = Flat.Instance;
			BackgroundColor = new Color(34, 34, 34, 255);
			BorderColor = new Color(70, 70, 70, 255);
			Padding = new Thickness(2f);
		}

		/// <summary>Adds the popup to the given canvas' overlay.</summary>
		public void Host(Canvas canvas)
		{
			if (ReferenceEquals(Parent, canvas.Overlay))
				return;

			_firstRow = 0;
			canvas.Overlay.Children.Add(this);
			InvalidateMeasure();
		}

		/// <summary>Removes the popup from whichever overlay currently hosts it.</summary>
		public void Unhost() => Parent?.Children.Remove(this);

		/// <summary>Scrolls the popup so the highlighted row is visible.</summary>
		public void EnsureHighlightVisible()
		{
			int rows = VisibleRows();
			if (rows <= 0)
				return;

			int highlight = _owner._highlightedIndex;

			if (highlight < _firstRow)
				_firstRow = highlight;
			else if (highlight >= _firstRow + rows)
				_firstRow = highlight - rows + 1;

			_firstRow = Math.Clamp(_firstRow, 0, Math.Max(0, _owner.Items.Count - rows));
		}

		protected override Vector2 MeasureOverride(Vector2 available)
		{
			var padding = Padding;
			float rowHeight = RowHeight();

			int rows = Math.Min(_owner.Items.Count, Math.Max(1, _owner.MaxVisibleItems));
			if (rowHeight > 0f)
				rows = Math.Min(rows, (int)(MathF.Max(0f, available.Y - padding.Vertical) / rowHeight));
			rows = Math.Clamp(rows, Math.Min(1, _owner.Items.Count), _owner.Items.Count);

			// As wide as the widest entry, but never narrower than the button it drops from.
			float width = MathF.Max(MinWidth, _owner.Bounds.Width);
			if (Font is { } font)
			{
				for (int i = 0; i < _owner.Items.Count; i++)
					width = MathF.Max(width, font.MeasureString(_owner.Items[i]).X + padding.Horizontal + RowPadding * 2f);
			}

			width = MathF.Min(width, MathF.Max(MinWidth, available.X));
			return new Vector2(width, rows * rowHeight + padding.Vertical);
		}

		public override void Update(float deltaSeconds)
		{
			var pointer = Canvas?.Router.PointerPosition;
			_owner.Highlight(pointer is { } position ? IndexAt(position) : -1);
		}

		public override void Draw(GuiRenderer renderer)
		{
			base.Draw(renderer);

			var font = Font;
			if (font == null)
				return;

			var theme = _owner.Theme;
			var accent = theme?.Accent ?? new Color(90, 140, 220, 255);
			var foreground = theme?.Foreground1 ?? new Color(210, 210, 210, 255);
			var background = BackgroundColor ?? new Color(34, 34, 34, 255);

			var content = ContentBounds;
			float rowHeight = RowHeight();
			int rows = VisibleRows();

			renderer.PushClip(content);

			for (int i = 0; i < rows; i++)
			{
				int index = _firstRow + i;
				if (index >= _owner.Items.Count)
					break;

				var row = new RectF(content.X, content.Y + i * rowHeight, content.Width, rowHeight);

				// Selection first: it stays the stronger tint even while it is also the highlighted row.
				if (index == _owner.SelectedIndex)
					renderer.DrawRect(row, Color.Lerp(background, accent, 0.62f));
				else if (index == _owner._highlightedIndex)
					renderer.DrawRect(row, Color.Lerp(background, accent, 0.32f));

				var item = _owner.Items[index];
				var size = font.MeasureString(item);
				renderer.DrawText(font, item, new Vector2(row.X + RowPadding, row.Y + (row.Height - size.Y) * 0.5f), foreground);
			}

			renderer.PopClip();

			DrawScrollIndicator(renderer, content, rows, theme?.Border ?? new Color(70, 70, 70, 255));
		}

		protected override void OnPointerDown(PointerButton button, Vector2 position)
		{
			if (button != PointerButton.Left)
				return;

			int index = IndexAt(position);
			if (index >= 0)
				_owner.SelectIndex(index);
		}

		/// <summary>A positive delta (wheel up) scrolls back, matching <see cref="ScrollContainer"/>.</summary>
		protected override void OnScroll(int delta)
		{
			int rows = VisibleRows();
			int maxFirst = Math.Max(0, _owner.Items.Count - rows);
			if (maxFirst == 0)
				return;

			_firstRow = Math.Clamp(_firstRow - delta, 0, maxFirst);
		}

		private SpriteFontBase? Font => _owner.Font;

		private float RowHeight() =>
			Font is { } font ? font.MeasureString("Ag").Y + RowPadding * 2f : 20f;

		private int VisibleRows()
		{
			float rowHeight = RowHeight();
			if (rowHeight <= 0f)
				return 0;

			int rows = (int)MathF.Floor(MathF.Max(0f, Bounds.Height - Padding.Vertical) / rowHeight);
			return Math.Clamp(rows, 0, _owner.Items.Count);
		}

		private int IndexAt(Vector2 position)
		{
			var content = ContentBounds;
			float rowHeight = RowHeight();
			if (rowHeight <= 0f || !content.Contains(position))
				return -1;

			int row = (int)((position.Y - content.Y) / rowHeight);
			if (row < 0 || row >= VisibleRows())
				return -1;

			int index = _firstRow + row;
			return index < _owner.Items.Count ? index : -1;
		}

		private void DrawScrollIndicator(GuiRenderer renderer, RectF content, int rows, Color color)
		{
			int count = _owner.Items.Count;
			if (count == 0 || rows <= 0 || count <= rows)
				return;

			float thumbHeight = MathF.Max(16f, content.Height * rows / count);
			int scrollable = count - rows;
			float offset = scrollable > 0
				? (content.Height - thumbHeight) * (_firstRow / (float)scrollable)
				: 0f;

			renderer.DrawRect(new RectF(content.Right - ScrollIndicatorWidth, content.Y + offset, ScrollIndicatorWidth, thumbHeight), color);
		}
	}
}
