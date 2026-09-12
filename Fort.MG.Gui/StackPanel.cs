using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

public enum Orientation
{
	Horizontal,
	Vertical,
}

/// <summary>Placement of a child across the stacking axis.</summary>
public enum Alignment
{
	Start,
	Center,
	End,
	Stretch,
}

/// <summary>
/// Flow layout: arranges visible children one after another along <see cref="Orientation"/>,
/// separated by <see cref="Spacing"/>, and aligned across the axis by
/// <see cref="ChildAlignment"/>. Scrolling is not handled here — wrap the panel in a
/// scroll container instead.
/// </summary>
public class StackPanel : Container
{
	private Orientation _orientation = Orientation.Vertical;
	private float _spacing;
	private Alignment _childAlignment = Alignment.Stretch;

	public Orientation Orientation
	{
		get => _orientation;
		set
		{
			if (_orientation != value)
			{
				_orientation = value;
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

	public Alignment ChildAlignment
	{
		get => _childAlignment;
		set
		{
			if (_childAlignment != value)
			{
				_childAlignment = value;
				InvalidateMeasure();
			}
		}
	}

	protected override Vector2 MeasureOverride(Vector2 available)
	{
		var content = new Vector2(
			MathF.Max(0, available.X - Padding.Horizontal),
			MathF.Max(0, available.Y - Padding.Vertical));

		float main = 0;
		float cross = 0;
		int visible = 0;

		for (int i = 0; i < Children.Count; i++)
		{
			var child = Children[i];
			if (!child.IsVisible)
				continue;

			child.Measure(content);
			var desired = child.DesiredSize;

			if (_orientation == Orientation.Vertical)
			{
				main += desired.Y;
				cross = MathF.Max(cross, desired.X);
			}
			else
			{
				main += desired.X;
				cross = MathF.Max(cross, desired.Y);
			}

			visible++;
		}

		if (visible > 1)
			main += _spacing * (visible - 1);

		return _orientation == Orientation.Vertical
			? new Vector2(cross + Padding.Horizontal, main + Padding.Vertical)
			: new Vector2(main + Padding.Horizontal, cross + Padding.Vertical);
	}

	protected override void ArrangeOverride(RectF final)
	{
		var content = ContentBounds;
		float offset = 0;

		for (int i = 0; i < Children.Count; i++)
		{
			var child = Children[i];
			if (!child.IsVisible)
				continue;

			var desired = child.DesiredSize;

			if (child.Position is { } explicitPosition)
			{
				// Explicitly positioned children are out of flow: they consume no stacking space.
				child.Arrange(new RectF(explicitPosition.X, explicitPosition.Y, desired.X, desired.Y));
				continue;
			}

			child.Arrange(PlaceInSlot(content, offset, desired));
			offset += (_orientation == Orientation.Vertical ? desired.Y : desired.X) + _spacing;
		}
	}

	private RectF PlaceInSlot(RectF content, float offset, Vector2 desired)
	{
		if (_orientation == Orientation.Vertical)
		{
			float width = _childAlignment == Alignment.Stretch ? content.Width : desired.X;
			float x = _childAlignment switch
			{
				Alignment.Center => content.X + (content.Width - width) * 0.5f,
				Alignment.End => content.Right - width,
				_ => content.X,
			};

			return new RectF(x, content.Y + offset, width, desired.Y);
		}

		float height = _childAlignment == Alignment.Stretch ? content.Height : desired.Y;
		float y = _childAlignment switch
		{
			Alignment.Center => content.Y + (content.Height - height) * 0.5f,
			Alignment.End => content.Bottom - height,
			_ => content.Y,
		};

		return new RectF(content.X + offset, y, desired.X, height);
	}
}
