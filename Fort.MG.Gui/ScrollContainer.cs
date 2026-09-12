using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// Scrolls a single <see cref="Content"/> child along <see cref="Orientation"/>.
///
/// The content is measured with an unbounded main axis (so it reports its full desired size),
/// arranged at the negated <see cref="ScrollOffset"/> and clipped: drawing is cut off with a scissor
/// rect and pointer input outside the viewport is ignored (<see cref="Widget.ClipBounds"/>). The mouse
/// wheel over the container, dragging the scrollbar thumb, clicking the scrollbar track and
/// <see cref="ScrollBy"/> all scroll it.
/// </summary>
public class ScrollContainer : Container
{
	private Widget? _content;
	private Orientation _orientation = Orientation.Vertical;
	private float _scrollOffset;
	private float _viewportSize;
	private float _extentSize;
	private float _scrollRate = 60f;
	private float _scrollBarThickness = 8f;
	private bool _showScrollBars = true;
	private bool _draggingThumb;
	private float _thumbGrabOffset;

	public ScrollContainer()
	{
		Background = Flat.Instance;
	}

	/// <summary>The single scrollable child, or null.</summary>
	public Widget? Content
	{
		get => _content;
		set
		{
			if (ReferenceEquals(_content, value))
				return;

			if (_content != null)
				Children.Remove(_content);

			_content = value;

			if (value != null)
				Children.Add(value);
		}
	}

	/// <summary>The axis the content scrolls along.</summary>
	public virtual Orientation Orientation
	{
		get => _orientation;
		set
		{
			if (_orientation == value)
				return;

			_orientation = value;
			InvalidateMeasure();
		}
	}

	/// <summary>
	/// Offset along <see cref="Orientation"/>. The value is clamped to the scrollable range, which is
	/// only known once the content has been measured — before the first layout it reads back as 0.
	/// </summary>
	public float ScrollOffset
	{
		get => ClampOffset(_scrollOffset);
		set
		{
			if (_scrollOffset == value)
				return;

			_scrollOffset = value;
			InvalidateArrange();
		}
	}

	/// <summary>Pixels scrolled per wheel notch.</summary>
	public float ScrollRate
	{
		get => _scrollRate;
		set => _scrollRate = MathF.Max(0f, value);
	}

	/// <summary>Reserves a gutter on the trailing edge and draws the scrollbar there.</summary>
	public bool ShowScrollBars
	{
		get => _showScrollBars;
		set
		{
			if (_showScrollBars == value)
				return;

			_showScrollBars = value;
			InvalidateMeasure();
		}
	}

	public float ScrollBarThickness
	{
		get => _scrollBarThickness;
		set
		{
			if (_scrollBarThickness == value)
				return;

			_scrollBarThickness = MathF.Max(1f, value);
			InvalidateMeasure();
		}
	}

	public Color? ScrollBarColor { get; set; }
	public Color? ScrollBarTrackColor { get; set; }

	/// <summary>True when the content is larger than the viewport along <see cref="Orientation"/>.</summary>
	public bool CanScroll => _extentSize > _viewportSize;

	/// <summary>Visible size along <see cref="Orientation"/>, as of the last layout.</summary>
	public float ViewportSize => _viewportSize;

	/// <summary>Content size along <see cref="Orientation"/>, as of the last layout.</summary>
	public float ExtentSize => _extentSize;

	/// <summary>Reserves the scrollbar gutter so content never runs under the scrollbar.</summary>
	public override Thickness ContentPadding
	{
		get
		{
			var padding = Padding;
			if (!_showScrollBars)
				return padding;

			return _orientation == Orientation.Vertical
				? new Thickness(padding.Left, padding.Top, padding.Right + _scrollBarThickness, padding.Bottom)
				: new Thickness(padding.Left, padding.Top, padding.Right, padding.Bottom + _scrollBarThickness);
		}
	}

	/// <summary>The visible area: drawing is clipped to it, pointer input outside it is ignored.</summary>
	public override RectF? ClipBounds => ContentBounds;

	protected override Vector2 MeasureOverride(Vector2 available)
	{
		var padding = ContentPadding;
		var content = new Vector2(
			MathF.Max(0, available.X - padding.Horizontal),
			MathF.Max(0, available.Y - padding.Vertical));

		if (_content == null || !_content.IsVisible)
			return new Vector2(padding.Horizontal, padding.Vertical);

		// The content may overflow along the scroll axis; that is what makes this container scrollable.
		var contentAvailable = _orientation == Orientation.Vertical
			? new Vector2(content.X, float.PositiveInfinity)
			: new Vector2(float.PositiveInfinity, content.Y);

		_content.Measure(contentAvailable);

		var desired = _content.DesiredSize;
		return new Vector2(desired.X + padding.Horizontal, desired.Y + padding.Vertical);
	}

	protected override void ArrangeOverride(RectF final)
	{
		var viewport = ContentBounds;
		_viewportSize = _orientation == Orientation.Vertical ? viewport.Height : viewport.Width;

		if (_content == null || !_content.IsVisible)
		{
			_extentSize = 0f;
			_scrollOffset = 0f;
			return;
		}

		var desired = _content.DesiredSize;
		_extentSize = _orientation == Orientation.Vertical ? desired.Y : desired.X;

		// Clamp here rather than in the setter so a content change re-clamps without re-entering layout.
		_scrollOffset = ClampOffset(_scrollOffset);

		var contentPosition = _orientation == Orientation.Vertical
			? new Vector2(viewport.X, viewport.Y - _scrollOffset)
			: new Vector2(viewport.X - _scrollOffset, viewport.Y);

		// The content keeps its own length along the scroll axis and fills the viewport across it.
		var contentSize = _orientation == Orientation.Vertical
			? new Vector2(viewport.Width, desired.Y)
			: new Vector2(desired.X, viewport.Height);

		_content.Arrange(new RectF(contentPosition.X, contentPosition.Y, contentSize.X, contentSize.Y));
	}

	public override void Draw(GuiRenderer renderer)
	{
		DrawBackground(renderer);
		DrawContent(renderer);
	}

	/// <summary>Clips and draws the children, then the scrollbar. Derived types add chrome in between.</summary>
	protected virtual void DrawContent(GuiRenderer renderer)
	{
		renderer.PushClip(ContentBounds);
		DrawChildren(renderer);
		renderer.PopClip();

		DrawScrollBar(renderer);
	}

	/// <summary>Scrolls by <paramref name="delta"/> pixels along <see cref="Orientation"/>.</summary>
	public void ScrollBy(float delta) => ScrollOffset = _scrollOffset + delta;

	public void ScrollToStart() => ScrollOffset = 0f;

	public void ScrollToEnd() => ScrollOffset = _extentSize - _viewportSize;

	/// <summary>The wheel scrolls along <see cref="Orientation"/>; a positive delta (wheel up) goes back.</summary>
	protected override void OnScroll(int delta) => ScrollBy(-delta * _scrollRate);

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left || !_showScrollBars || !CanScroll)
			return;

		var thumb = ThumbRect;

		if (thumb.Contains(position))
		{
			_draggingThumb = true;
			_thumbGrabOffset = _orientation == Orientation.Vertical ? position.Y - thumb.Y : position.X - thumb.X;
			return;
		}

		if (!TrackRect.Contains(position))
			return;

		// Clicking the track pages one viewport towards the click.
		bool afterThumb = _orientation == Orientation.Vertical
			? position.Y > thumb.Y
			: position.X > thumb.X;
		ScrollBy(afterThumb ? _viewportSize : -_viewportSize);
	}

	protected override void OnPointerDrag(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left || !_draggingThumb)
			return;

		var track = TrackRect;
		float trackLength = _orientation == Orientation.Vertical ? track.Height : track.Width;
		float travel = trackLength - ThumbSize();
		if (travel <= 0f)
			return;

		float local = (_orientation == Orientation.Vertical ? position.Y - track.Y : position.X - track.X) - _thumbGrabOffset;
		float normalized = Math.Clamp(local / travel, 0f, 1f);
		ScrollOffset = normalized * (_extentSize - _viewportSize);
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		if (button == PointerButton.Left)
			_draggingThumb = false;
	}

	/// <summary>True when the pointer is on the scrollbar, so derived types can leave it to this class.</summary>
	protected bool IsOnScrollBar(Vector2 position) =>
		_showScrollBars && CanScroll && TrackRect.Contains(position);

	protected override Color ResolveBackgroundColor() =>
		BackgroundColor ?? Theme?.Background2 ?? new Color(30, 30, 30, 255);

	private RectF TrackRect => _orientation == Orientation.Vertical
		? new RectF(Bounds.Right - _scrollBarThickness, Bounds.Y, _scrollBarThickness, Bounds.Height)
		: new RectF(Bounds.X, Bounds.Bottom - _scrollBarThickness, Bounds.Width, _scrollBarThickness);

	private RectF ThumbRect
	{
		get
		{
			var track = TrackRect;
			float trackLength = _orientation == Orientation.Vertical ? track.Height : track.Width;
			float thumbLength = ThumbSize();
			float range = _extentSize - _viewportSize;

			float offset = range > 0f && trackLength > thumbLength
				? (ClampOffset(_scrollOffset) / range) * (trackLength - thumbLength)
				: 0f;

			return _orientation == Orientation.Vertical
				? new RectF(track.X, track.Y + offset, track.Width, thumbLength)
				: new RectF(track.X + offset, track.Y, thumbLength, track.Height);
		}
	}

	private float ThumbSize()
	{
		var track = TrackRect;
		float trackLength = _orientation == Orientation.Vertical ? track.Height : track.Width;
		float ratio = _extentSize > 0f ? MathF.Min(1f, _viewportSize / _extentSize) : 1f;
		return MathF.Max(MathF.Min(24f, trackLength), trackLength * ratio);
	}

	private void DrawScrollBar(GuiRenderer renderer)
	{
		if (!_showScrollBars || !CanScroll)
			return;

		var theme = Theme;
		var trackColor = ScrollBarTrackColor ?? theme?.Background1 ?? new Color(40, 40, 40, 255);
		var thumbColor = ScrollBarColor ?? theme?.Border ?? new Color(70, 70, 70, 255);

		if (_draggingThumb)
			thumbColor = Color.Lerp(thumbColor, Color.White, 0.2f);

		renderer.DrawRect(TrackRect, trackColor);
		renderer.DrawRect(ThumbRect, thumbColor);
	}

	private float ClampOffset(float offset) =>
		Math.Clamp(offset, 0f, MathF.Max(0f, _extentSize - _viewportSize));
}
