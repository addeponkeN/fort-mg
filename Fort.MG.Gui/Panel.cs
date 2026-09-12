using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// A widget that owns and lays out children. The base implementation places each
/// child at its explicit <see cref="Widget.Position"/> (or the content origin) at its
/// desired size. <see cref="StackPanel"/> adds flow layout.
/// </summary>
public class Panel : Widget
{
	private Thickness _padding;

	/// <summary>Padding around the content area. Changing it invalidates layout.</summary>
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

	/// <summary>
	/// Space reserved around the content. Defaults to <see cref="Padding"/>; derived panels add
	/// their own chrome on top of it (e.g. <see cref="Window"/> reserves its title bar).
	/// </summary>
	public virtual Thickness ContentPadding => _padding;

	public virtual RectF ContentBounds => new(
		Bounds.X + ContentPadding.Left,
		Bounds.Y + ContentPadding.Top,
		MathF.Max(0, Bounds.Width - ContentPadding.Horizontal),
		MathF.Max(0, Bounds.Height - ContentPadding.Vertical));

	protected override Vector2 MeasureOverride(Vector2 available)
	{
		var padding = ContentPadding;
		var content = new Vector2(
			MathF.Max(0, available.X - padding.Horizontal),
			MathF.Max(0, available.Y - padding.Vertical));

		float maxWidth = 0;
		float maxHeight = 0;

		for (int i = 0; i < Children.Count; i++)
		{
			var child = Children[i];
			if (!child.IsVisible)
				continue;

			child.Measure(content);
			maxWidth = MathF.Max(maxWidth, child.DesiredSize.X);
			maxHeight = MathF.Max(maxHeight, child.DesiredSize.Y);
		}

		return new Vector2(maxWidth + padding.Horizontal, maxHeight + padding.Vertical);
	}

	protected override void ArrangeOverride(RectF final)
	{
		var content = ContentBounds;

		for (int i = 0; i < Children.Count; i++)
		{
			var child = Children[i];
			if (!child.IsVisible)
				continue;

			var position = child.Position ?? content.Position;
			child.Arrange(new RectF(position.X, position.Y, child.DesiredSize.X, child.DesiredSize.Y));
		}
	}

	public override void Draw(GuiRenderer renderer) => DrawChildren(renderer);

	/// <summary>Draws the visible children in order. Derived panels call this after their own chrome.</summary>
	protected void DrawChildren(GuiRenderer renderer)
	{
		for (int i = 0; i < Children.Count; i++)
		{
			var child = Children[i];
			if (child.IsVisible)
				child.Draw(renderer);
		}
	}

	/// <summary>Finds the first descendant (depth-first) of the given type.</summary>
	public T? FindDescendant<T>() where T : Widget => FindDescendant<T>(this);

	public T? FindDescendant<T>(string? name) where T : Widget => FindDescendant<T>(this, name);

	private static T? FindDescendant<T>(Widget root) where T : Widget
	{
		for (int i = 0; i < root.Children.Count; i++)
		{
			var child = root.Children[i];
			if (child is T match)
				return match;

			if (FindDescendant<T>(child) is T nested)
				return nested;
		}

		return null;
	}

	private static T? FindDescendant<T>(Widget root, string? name) where T : Widget
	{
		for (int i = 0; i < root.Children.Count; i++)
		{
			var child = root.Children[i];
			if (child is T match && (name == null || child.Name == name))
				return match;

			if (FindDescendant<T>(child, name) is T nested)
				return nested;
		}

		return null;
	}
}
