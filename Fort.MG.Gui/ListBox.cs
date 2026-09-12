using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui;

/// <summary>
/// A scrollable, single-selection list of display rows — usually <see cref="Label"/>s.
///
/// Clicking a row selects it, dragging keeps selecting while the button is held, arrow/Home/End move
/// the selection while focused (scrolling it into view) and PageUp/PageDown page the list.
/// <see cref="SelectionChanged"/> reports the row index.
///
/// The rows are display-only: the row host is not hit-test visible, so the list box itself receives
/// every click and maps it to a row. An interactive row widget (a <see cref="Button"/>, a
/// <see cref="TextBox"/>) therefore cannot be clicked while the list owns the pointer — place such a
/// widget next to the list instead.
/// </summary>
public class ListBox : ScrollContainer
{
	private readonly StackPanel _rows = new() { Orientation = Orientation.Vertical, IsHitTestVisible = false };
	private int _selectedIndex = -1;
	private int _hoveredIndex = -1;
	private bool _dragging;

	public ListBox()
	{
		IsFocusable = true;
		Content = _rows;
	}

	/// <summary>The rows, in display order. Mutating the list re-measures the list box.</summary>
	public IList<Widget> Items => _rows.Children;

	/// <summary>Space between rows.</summary>
	public float ItemSpacing
	{
		get => _rows.Spacing;
		set => _rows.Spacing = value;
	}

	/// <summary>Placement of the rows across the stacking axis.</summary>
	public Alignment ItemAlignment
	{
		get => _rows.ChildAlignment;
		set => _rows.ChildAlignment = value;
	}

	/// <summary>Both the stacking axis of the rows and the axis the list scrolls along.</summary>
	public override Orientation Orientation
	{
		get => base.Orientation;
		set
		{
			base.Orientation = value;
			_rows.Orientation = value;
		}
	}

	/// <summary>Index of the selected row, or -1 when nothing is selected.</summary>
	public int SelectedIndex
	{
		get => _selectedIndex;
		set
		{
			int clamped = Math.Clamp(value, -1, _rows.Children.Count - 1);
			if (clamped == _selectedIndex)
				return;

			_selectedIndex = clamped;
			SelectionChanged?.Invoke(clamped);
			ScrollSelectionIntoView();
		}
	}

	/// <summary>The selected row, or null.</summary>
	public Widget? SelectedItem =>
		_selectedIndex >= 0 && _selectedIndex < _rows.Children.Count ? _rows.Children[_selectedIndex] : null;

	public Color? SelectionColor { get; set; }
	public Color? HoverColor { get; set; }

	/// <summary>Raised with the new index whenever the selection changes, programmatic changes included.</summary>
	public event Action<int>? SelectionChanged;

	public void AddItem(Widget item) => _rows.Children.Add(item);

	public void ClearItems()
	{
		_rows.Children.Clear();
		SelectedIndex = -1;
	}

	public override void Update(float deltaSeconds)
	{
		// Hover comes from the router's pointer position, so it needs no input statics (headless-safe).
		var pointer = Canvas?.Router.PointerPosition;
		_hoveredIndex = pointer is { } position && ContentBounds.Contains(position) ? IndexAt(position) : -1;
	}

	public override void Draw(GuiRenderer renderer)
	{
		DrawBackground(renderer);
		DrawHighlight(renderer);
		DrawContent(renderer);
	}

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left)
			return;

		base.OnPointerDown(button, position); // scrollbar thumb / track

		if (IsOnScrollBar(position))
			return;

		_dragging = true;
		SelectAt(position);
	}

	protected override void OnPointerDrag(PointerButton button, Vector2 position)
	{
		base.OnPointerDrag(button, position);

		if (button != PointerButton.Left || !_dragging)
			return;

		SelectAt(position);
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		base.OnPointerUp(button, position);

		if (button == PointerButton.Left)
			_dragging = false;
	}

	protected override void OnKeyDown(Keys key, KeyModifiers modifiers)
	{
		int count = _rows.Children.Count;
		if (count == 0)
			return;

		switch (key)
		{
			case Keys.Down when Orientation == Orientation.Vertical:
			case Keys.Right when Orientation == Orientation.Horizontal:
				SelectedIndex = Math.Min(count - 1, _selectedIndex + 1);
				break;
			case Keys.Up when Orientation == Orientation.Vertical:
			case Keys.Left when Orientation == Orientation.Horizontal:
				SelectedIndex = Math.Max(0, _selectedIndex - 1);
				break;
			case Keys.Home:
				SelectedIndex = 0;
				break;
			case Keys.End:
				SelectedIndex = count - 1;
				break;
			case Keys.PageDown:
				ScrollBy(ViewportSize);
				break;
			case Keys.PageUp:
				ScrollBy(-ViewportSize);
				break;
		}
	}

	/// <summary>Scrolls the selected row into view. A no-op when nothing is selected.</summary>
	public void ScrollSelectionIntoView()
	{
		var item = SelectedItem;
		if (item == null)
			return;

		var viewport = ContentBounds;
		var row = item.Bounds;

		if (Orientation == Orientation.Vertical)
		{
			if (row.Y < viewport.Y)
				ScrollBy(row.Y - viewport.Y);
			else if (row.Bottom > viewport.Bottom)
				ScrollBy(row.Bottom - viewport.Bottom);
		}
		else
		{
			if (row.X < viewport.X)
				ScrollBy(row.X - viewport.X);
			else if (row.Right > viewport.Right)
				ScrollBy(row.Right - viewport.Right);
		}
	}

	private void SelectAt(Vector2 position)
	{
		if (!ContentBounds.Contains(position))
			return;

		int index = IndexAt(position);
		if (index >= 0)
			SelectedIndex = index;
	}

	private int IndexAt(Vector2 position)
	{
		for (int i = 0; i < _rows.Children.Count; i++)
		{
			if (_rows.Children[i].Bounds.Contains(position))
				return i;
		}

		return -1;
	}

	private void DrawHighlight(GuiRenderer renderer)
	{
		var background = ResolveBackgroundColor();
		var accent = Theme?.Accent ?? new Color(90, 140, 220, 255);

		renderer.PushClip(ContentBounds);

		if (_hoveredIndex >= 0 && _hoveredIndex != _selectedIndex)
			DrawRow(renderer, _hoveredIndex, HoverColor ?? Color.Lerp(background, accent, 0.18f));

		if (_selectedIndex >= 0)
			DrawRow(renderer, _selectedIndex, SelectionColor ?? Color.Lerp(background, accent, 0.45f));

		renderer.PopClip();
	}

	private void DrawRow(GuiRenderer renderer, int index, Color color)
	{
		if (index < 0 || index >= _rows.Children.Count)
			return;

		renderer.DrawRect(_rows.Children[index].Bounds, color);
	}
}
