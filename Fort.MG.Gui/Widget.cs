using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

[assembly: InternalsVisibleTo("Fort.MG.Gui.Tests")]

namespace Fort.MG.Gui;

/// <summary>
/// A float rectangle used for layout. Rendering converts it to an integer <see cref="Microsoft.Xna.Framework.Rectangle"/>.
/// </summary>
public struct RectF
{
	public float X;
	public float Y;
	public float Width;
	public float Height;

	public RectF(float x, float y, float width, float height)
	{
		X = x;
		Y = y;
		Width = width;
		Height = height;
	}

	public RectF(Vector2 position, Vector2 size)
		: this(position.X, position.Y, size.X, size.Y)
	{
	}

	public float Left => X;
	public float Top => Y;
	public float Right => X + Width;
	public float Bottom => Y + Height;
	public Vector2 Position => new(X, Y);
	public Vector2 Size => new(Width, Height);
	public Vector2 Center => new(X + Width * 0.5f, Y + Height * 0.5f);

	public bool Contains(Vector2 point) =>
		point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;

	public void Inflate(float horizontal, float vertical)
	{
		X -= horizontal;
		Y -= vertical;
		Width += horizontal * 2f;
		Height += vertical * 2f;
	}

	/// <summary>
	/// Integer rectangle covering this rect: floor the origin, ceil the extent, so adjacent
	/// rects never leave a 1px seam.
	/// </summary>
	public Rectangle ToRectangle()
	{
		int x = (int)MathF.Floor(X);
		int y = (int)MathF.Floor(Y);
		int right = (int)MathF.Ceiling(Right);
		int bottom = (int)MathF.Ceiling(Bottom);
		return new Rectangle(x, y, Math.Max(0, right - x), Math.Max(0, bottom - y));
	}

	public static bool operator ==(RectF a, RectF b) =>
		a.X == b.X && a.Y == b.Y && a.Width == b.Width && a.Height == b.Height;

	public static bool operator !=(RectF a, RectF b) => !(a == b);

	public override bool Equals(object? obj) => obj is RectF other && this == other;

	public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);

	public override string ToString() => $"({X}, {Y}, {Width}, {Height})";
}

/// <summary>
/// Padding around the content area of a panel.
/// </summary>
public struct Thickness
{
	public float Left;
	public float Top;
	public float Right;
	public float Bottom;

	public Thickness(float uniform)
	{
		Left = Top = Right = Bottom = uniform;
	}

	public Thickness(float horizontal, float vertical)
	{
		Left = Right = horizontal;
		Top = Bottom = vertical;
	}

	public Thickness(float left, float top, float right, float bottom)
	{
		Left = left;
		Top = top;
		Right = right;
		Bottom = bottom;
	}

	public float Horizontal => Left + Right;
	public float Vertical => Top + Bottom;

	public static implicit operator Thickness(float uniform) => new(uniform);
}

public enum PointerButton
{
	Left,
	Right,
	Middle,
}

/// <summary>Modifier keys held when a key went down, delivered with <see cref="Widget"/> key events.</summary>
[Flags]
public enum KeyModifiers
{
	None = 0,
	Shift = 1,
	Control = 2,
}

/// <summary>
/// Base class for every element of the UI tree.
///
/// Lifecycle:
///   - <see cref="Measure"/> computes <see cref="DesiredSize"/> when the measure state is dirty.
///   - <see cref="Arrange"/> assigns <see cref="Bounds"/> when the arrange state is dirty.
///   - <see cref="Update"/> runs per frame (animations, caret blink, ...) — never layout.
///   - <see cref="Draw"/> issues draw calls through the renderer owned by the canvas.
///
/// Input is routed by <see cref="InputRouter"/>: it hit-tests the tree and calls the
/// OnPointer*/OnKey*/OnTextInput/Activate virtuals below.
/// </summary>
public abstract class Widget
{
	internal Widget? _parent;
	private WidgetCollection? _children;
	private Vector2? _size;
	private Vector2? _position;
	private bool _isMeasureDirty = true;
	private bool _isArrangeDirty = true;
	private Vector2 _lastAvailable;

	public Widget? Parent => _parent;

	public WidgetCollection Children => _children ??= new WidgetCollection(this);

	/// <summary>The canvas this widget belongs to, found by walking up the tree.</summary>
	public Canvas? Canvas => this as Canvas ?? _parent?.Canvas;

	/// <summary>Explicit size override. When set, measure returns this instead of measuring content.</summary>
	public Vector2? Size
	{
		get => _size;
		set
		{
			if (_size != value)
			{
				_size = value;
				InvalidateMeasure();
			}
		}
	}

	/// <summary>Explicit position override, in canvas coordinates (absolute; the parent's content origin is not added).</summary>
	public Vector2? Position
	{
		get => _position;
		set
		{
			if (_position != value)
			{
				_position = value;
				InvalidateArrange();
			}
		}
	}

	public string? Name { get; set; }
	public object? Tag { get; set; }

	private bool _isVisible = true;

	public bool IsVisible
	{
		get => _isVisible;
		set
		{
			if (_isVisible != value)
			{
				_isVisible = value;
				if (Parent != null)
					Parent.InvalidateMeasure();
			}
		}
	}

	public bool IsEnabled { get; set; } = true;

	/// <summary>When false this widget and its subtree are ignored by hit testing.</summary>
	public bool IsHitTestVisible { get; set; } = true;

	public bool IsFocusable { get; set; }

	/// <summary>Raised by the default <see cref="OnClick"/> implementation.</summary>
	public event Action? Clicked;

	public RectF Bounds { get; private set; }
	public Vector2 DesiredSize { get; private set; }
	public float X => Bounds.X;
	public float Y => Bounds.Y;
	public float Width => Bounds.Width;
	public float Height => Bounds.Height;
	public bool IsFocused { get; internal set; }

	public Theme? Theme => Canvas?.Theme;

	// ----- layout -----------------------------------------------------------

	public virtual void InvalidateMeasure() // bubbles to the root canvas
	{
		_isMeasureDirty = true;
		_isArrangeDirty = true;
		_parent?.InvalidateMeasure();
	}

	public virtual void InvalidateArrange() // bubbles to the root canvas
	{
		_isArrangeDirty = true;
		_parent?.InvalidateArrange();
	}

	/// <summary>Measures this widget if dirty and returns its desired size.</summary>
	public Vector2 Measure(Vector2 available)
	{
		// Re-measure when the available size changed, otherwise a stale desired size would stick.
		if (_isMeasureDirty || _lastAvailable != available)
		{
			_lastAvailable = available;

			// Children are measured even when an explicit Size is set, otherwise they stay at zero.
			var measured = MeasureOverride(_size ?? available);
			DesiredSize = _size ?? measured;

			_isMeasureDirty = false;
			_isArrangeDirty = true;
		}

		return DesiredSize;
	}

	/// <summary>Arranges this widget into <paramref name="final"/> and arranges its children.</summary>
	public void Arrange(RectF final)
	{
		if (_isArrangeDirty || Bounds != final)
		{
			Bounds = final;
			ArrangeOverride(final);
			_isArrangeDirty = false;
		}
	}

	protected virtual Vector2 MeasureOverride(Vector2 available) => Vector2.Zero;

	protected virtual void ArrangeOverride(RectF final)
	{
	}

	// ----- lifecycle --------------------------------------------------------

	public virtual void AddedToTree()
	{
	}

	public virtual void RemovedFromTree()
	{
	}

	public virtual void Update(float deltaSeconds)
	{
	}

	internal void UpdateTree(float deltaSeconds)
	{
		if (!IsVisible)
			return;

		Update(deltaSeconds);
		if (_children != null)
		{
			for (int i = 0; i < _children.Count; i++)
				_children[i].UpdateTree(deltaSeconds);
		}
	}

	public virtual void Draw(GuiRenderer renderer)
	{
	}

	// ----- input (called by InputRouter) ------------------------------------

	/// <summary>Per-widget hit test: visible, hit-testable, enabled and inside <see cref="Bounds"/>.</summary>
	public virtual bool HitTest(Vector2 point) =>
		IsVisible && IsHitTestVisible && IsEnabled && Bounds.Contains(point);

	/// <summary>
	/// When set, this widget clips its subtree: <see cref="HitTestTree"/> skips the subtree outside it
	/// and drawing is cut off with <see cref="GuiRenderer.PushClip"/>. <see cref="ScrollContainer"/> is
	/// the built-in user; the rect is normally a subset of <see cref="Bounds"/>.
	/// </summary>
	public virtual RectF? ClipBounds => null;

	/// <summary>
	/// Top-most-first hit test of this widget and its subtree: children before self, last child first.
	/// A <see cref="ClipBounds"/> cuts off the *subtree* — a scrolled-out row never takes input that
	/// belongs to a widget drawn behind the clipped area — but the widget itself stays hit-testable in
	/// its own <see cref="Bounds"/>, because a clipped widget still owns chrome outside the clip
	/// (<see cref="ScrollContainer"/>'s scrollbar).
	/// </summary>
	public virtual Widget? HitTestTree(Vector2 point)
	{
		if (!IsVisible || !IsHitTestVisible || !IsEnabled)
			return null;

		if (ClipBounds is not { } clip || clip.Contains(point))
		{
			// Walk _children, not Children: a leaf must not materialise an empty child list per hit test.
			var children = _children;
			if (children != null)
			{
				for (int i = children.Count - 1; i >= 0; i--)
				{
					if (children[i].HitTestTree(point) is { } hit)
						return hit;
				}
			}
		}

		return HitTest(point) ? this : null;
	}

	protected virtual void OnPointerEnter()
	{
	}

	protected virtual void OnPointerLeave()
	{
	}

	protected virtual void OnPointerDown(PointerButton button, Vector2 position)
	{
	}

	protected virtual void OnPointerUp(PointerButton button, Vector2 position)
	{
	}

	protected virtual void OnPointerDrag(PointerButton button, Vector2 position)
	{
	}

	protected virtual void OnClick(PointerButton button, Vector2 position) => Clicked?.Invoke();

	protected virtual void OnScroll(int delta)
	{
	}

	protected virtual void OnKeyDown(Keys key, KeyModifiers modifiers)
	{
	}

	protected virtual void OnTextInput(char character)
	{
	}

	/// <summary>Invoked when the widget gains or loses keyboard focus.</summary>
	public virtual void OnFocusChanged(bool focused)
	{
	}

	/// <summary>Invoked when the focused widget is activated (Enter / Space).</summary>
	public virtual void Activate()
	{
	}

	/// <summary>Raises the <see cref="Clicked"/> event. Derived widgets call this from <see cref="Activate"/>.</summary>
	protected void RaiseClicked() => Clicked?.Invoke();

	// ----- internal input dispatch ------------------------------------------

	internal void RaisePointerEnter() => OnPointerEnter();
	internal void RaisePointerLeave() => OnPointerLeave();
	internal void RaisePointerDown(PointerButton button, Vector2 position) => OnPointerDown(button, position);
	internal void RaisePointerUp(PointerButton button, Vector2 position) => OnPointerUp(button, position);
	internal void RaisePointerDrag(PointerButton button, Vector2 position) => OnPointerDrag(button, position);
	internal void RaiseClick(PointerButton button, Vector2 position) => OnClick(button, position);
	internal void RaiseScroll(int delta) => OnScroll(delta);
	internal void RaiseKeyDown(Keys key, KeyModifiers modifiers) => OnKeyDown(key, modifiers);
	internal void RaiseTextInput(char character) => OnTextInput(character);
	internal void SetFocused(bool focused)
	{
		if (IsFocused == focused)
			return;
		IsFocused = focused;
		OnFocusChanged(focused);
	}
}

/// <summary>
/// The single, ordered child list of a <see cref="Widget"/>. Adding/removing keeps
/// parent links, canvas discovery and layout invalidation in sync.
/// </summary>
public sealed class WidgetCollection : IList<Widget>
{
	private readonly Widget _owner;
	private readonly List<Widget> _items = new();

	internal WidgetCollection(Widget owner) => _owner = owner;

	public int Count => _items.Count;
	public bool IsReadOnly => false;

	public Widget this[int index]
	{
		get => _items[index];
		set => throw new NotSupportedException("Replace items via Remove + Insert.");
	}

	public void Add(Widget item) => Insert(Count, item);

	public void Insert(int index, Widget item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if (item._parent != null)
			item._parent.Children.Remove(item);

		item._parent = _owner;
		_items.Insert(index, item);
		item.AddedToTree();
		_owner.InvalidateMeasure();
	}

	public bool Remove(Widget item)
	{
		ArgumentNullException.ThrowIfNull(item);

		int index = _items.IndexOf(item);
		if (index < 0)
			return false;

		_items.RemoveAt(index);
		item._parent = null;
		item.RemovedFromTree();
		_owner.InvalidateMeasure();
		return true;
	}

	public void RemoveAt(int index)
	{
		var item = _items[index];
		_items.RemoveAt(index);
		item._parent = null;
		item.RemovedFromTree();
		_owner.InvalidateMeasure();
	}

	public void Clear()
	{
		if (_items.Count == 0)
			return;

		for (int i = _items.Count - 1; i >= 0; i--)
		{
			var item = _items[i];
			_items.RemoveAt(i);
			item._parent = null;
			item.RemovedFromTree();
		}

		_owner.InvalidateMeasure();
	}

	public bool Contains(Widget item) => _items.Contains(item);
	public void CopyTo(Widget[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);
	public int IndexOf(Widget item) => _items.IndexOf(item);
	public IEnumerator<Widget> GetEnumerator() => _items.GetEnumerator();
	System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
