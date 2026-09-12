using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Fort.MG.Gui;

/// <summary>
/// A background drawable: paints a rectangle without participating in layout, hit testing
/// or the widget tree. Widgets hold an optional <see cref="Background"/> and draw it behind
/// their content, so backgrounds compose with every widget instead of being widgets themselves.
/// </summary>
public abstract class Background
{
	public abstract void Draw(GuiRenderer renderer, RectF bounds, Color color);
}

/// <summary>Solid fill — the default background.</summary>
public sealed class Flat : Background
{
	public static Flat Instance { get; } = new();

	public override void Draw(GuiRenderer renderer, RectF bounds, Color color) =>
		renderer.DrawRect(bounds, color);
}

public enum SliceOrientation
{
	Horizontal,
	Vertical,
}

/// <summary>
/// A texture split into a fixed start slice, a stretchable middle and a fixed end slice.
/// Start/end sizes come from <see cref="Slices"/>: <c>Left</c>/<c>Right</c> for a
/// horizontal slice, <c>Top</c>/<c>Bottom</c> for a vertical one.
/// </summary>
public sealed class ThreeSlice : Background
{
	public Texture2D? Texture { get; set; }
	public SliceOrientation Orientation { get; set; } = SliceOrientation.Horizontal;
	public Thickness Slices { get; set; }

	public ThreeSlice()
	{
	}

	public ThreeSlice(Texture2D texture, Thickness slices, SliceOrientation orientation = SliceOrientation.Horizontal)
	{
		Texture = texture;
		Slices = slices;
		Orientation = orientation;
	}

	public override void Draw(GuiRenderer renderer, RectF bounds, Color color)
	{
		if (Texture == null || bounds.Width <= 0 || bounds.Height <= 0)
		{
			renderer.DrawRect(bounds, color);
			return;
		}

		if (!HasMiddleSlice(Texture))
		{
			// The source has no stretchable middle region: stretching the whole texture is the
			// only artifact-free option (skipping it would leave a transparent hole).
			renderer.DrawTexture(Texture, bounds, null, color);
			return;
		}

		if (Orientation == SliceOrientation.Horizontal)
			DrawHorizontal(renderer, bounds, color);
		else
			DrawVertical(renderer, bounds, color);
	}

	private bool HasMiddleSlice(Texture2D texture)
	{
		if (Orientation == SliceOrientation.Horizontal)
		{
			int start = Clamp(Slices.Left, texture.Width);
			int end = Clamp(Slices.Right, texture.Width - start);
			return texture.Width - start - end > 0;
		}

		int top = Clamp(Slices.Top, texture.Height);
		int bottom = Clamp(Slices.Bottom, texture.Height - top);
		return texture.Height - top - bottom > 0;
	}

	private void DrawHorizontal(GuiRenderer renderer, RectF bounds, Color color)
	{
		var texture = Texture!;
		int sourceHeight = texture.Height;

		int start = Clamp(Slices.Left, texture.Width);
		int end = Clamp(Slices.Right, texture.Width - start);
		int middleSource = texture.Width - start - end;

		float startSize = MathF.Min(start, bounds.Width * 0.5f);
		float endSize = MathF.Min(end, bounds.Width - startSize);
		float middleSize = bounds.Width - startSize - endSize;

		if (middleSize > 0 && middleSource > 0)
		{
			renderer.DrawTexture(
				texture,
				new RectF(bounds.X + startSize, bounds.Y, middleSize, bounds.Height),
				new Rectangle(start, 0, middleSource, sourceHeight),
				color);
		}

		if (startSize > 0)
			renderer.DrawTexture(texture, new RectF(bounds.X, bounds.Y, startSize, bounds.Height), new Rectangle(0, 0, start, sourceHeight), color);

		if (endSize > 0)
			renderer.DrawTexture(
				texture,
				new RectF(bounds.Right - endSize, bounds.Y, endSize, bounds.Height),
				new Rectangle(texture.Width - end, 0, end, sourceHeight),
				color);
	}

	private void DrawVertical(GuiRenderer renderer, RectF bounds, Color color)
	{
		var texture = Texture!;
		int sourceWidth = texture.Width;

		int start = Clamp(Slices.Top, texture.Height);
		int end = Clamp(Slices.Bottom, texture.Height - start);
		int middleSource = texture.Height - start - end;

		float startSize = MathF.Min(start, bounds.Height * 0.5f);
		float endSize = MathF.Min(end, bounds.Height - startSize);
		float middleSize = bounds.Height - startSize - endSize;

		if (middleSize > 0 && middleSource > 0)
		{
			renderer.DrawTexture(
				texture,
				new RectF(bounds.X, bounds.Y + startSize, bounds.Width, middleSize),
				new Rectangle(0, start, sourceWidth, middleSource),
				color);
		}

		if (startSize > 0)
			renderer.DrawTexture(texture, new RectF(bounds.X, bounds.Y, bounds.Width, startSize), new Rectangle(0, 0, sourceWidth, start), color);

		if (endSize > 0)
			renderer.DrawTexture(
				texture,
				new RectF(bounds.X, bounds.Bottom - endSize, bounds.Width, endSize),
				new Rectangle(0, texture.Height - end, sourceWidth, end),
				color);
	}

	private static int Clamp(float value, int max) => (int)MathF.Max(0, MathF.Min(value, max));
}

/// <summary>
/// A texture split into nine regions: four fixed corners, four stretched edges and a
/// stretched center. <see cref="Slices"/> is the border thickness inside the texture.
/// </summary>
public sealed class NineSlice : Background
{
	public Texture2D? Texture { get; set; }
	public Thickness Slices { get; set; }

	public NineSlice()
	{
	}

	public NineSlice(Texture2D texture, Thickness slices)
	{
		Texture = texture;
		Slices = slices;
	}

	public NineSlice(Texture2D texture, float slice)
		: this(texture, new Thickness(slice))
	{
	}

	public override void Draw(GuiRenderer renderer, RectF bounds, Color color)
	{
		if (Texture == null || bounds.Width <= 0 || bounds.Height <= 0)
		{
			renderer.DrawRect(bounds, color);
			return;
		}

		var texture = Texture;

		float left = Math.Clamp(Slices.Left, 0, texture.Width);
		float right = Math.Clamp(Slices.Right, 0, texture.Width - left);
		float top = Math.Clamp(Slices.Top, 0, texture.Height);
		float bottom = Math.Clamp(Slices.Bottom, 0, texture.Height - top);

		// Destination slices may not exceed the target rectangle.
		float leftSize = MathF.Min(left, bounds.Width * 0.5f);
		float rightSize = MathF.Min(right, bounds.Width - leftSize);
		float topSize = MathF.Min(top, bounds.Height * 0.5f);
		float bottomSize = MathF.Min(bottom, bounds.Height - topSize);

		float centerWidth = bounds.Width - leftSize - rightSize;
		float centerHeight = bounds.Height - topSize - bottomSize;

		int sourceCenterWidth = texture.Width - (int)left - (int)right;
		int sourceCenterHeight = texture.Height - (int)top - (int)bottom;

		if (sourceCenterWidth <= 0 || sourceCenterHeight <= 0)
		{
			// No stretchable center region: stretching the whole texture avoids a transparent hole.
			renderer.DrawTexture(texture, bounds, null, color);
			return;
		}

		float centerX = bounds.X + leftSize;
		float centerY = bounds.Y + topSize;

		// Edges then center, so stretched regions never overlap the fixed corners.
		if (centerWidth > 0 && centerHeight > 0 && sourceCenterWidth > 0 && sourceCenterHeight > 0)
			renderer.DrawTexture(texture, new RectF(centerX, centerY, centerWidth, centerHeight), new Rectangle((int)left, (int)top, sourceCenterWidth, sourceCenterHeight), color);

		if (centerWidth > 0 && topSize > 0 && sourceCenterWidth > 0)
			renderer.DrawTexture(texture, new RectF(centerX, bounds.Y, centerWidth, topSize), new Rectangle((int)left, 0, sourceCenterWidth, (int)top), color);

		if (centerWidth > 0 && bottomSize > 0 && sourceCenterWidth > 0)
			renderer.DrawTexture(texture, new RectF(centerX, bounds.Bottom - bottomSize, centerWidth, bottomSize), new Rectangle((int)left, texture.Height - (int)bottom, sourceCenterWidth, (int)bottom), color);

		if (centerHeight > 0 && leftSize > 0 && sourceCenterHeight > 0)
			renderer.DrawTexture(texture, new RectF(bounds.X, centerY, leftSize, centerHeight), new Rectangle(0, (int)top, (int)left, sourceCenterHeight), color);

		if (centerHeight > 0 && rightSize > 0 && sourceCenterHeight > 0)
			renderer.DrawTexture(texture, new RectF(bounds.Right - rightSize, centerY, rightSize, centerHeight), new Rectangle(texture.Width - (int)right, (int)top, (int)right, sourceCenterHeight), color);

		if (leftSize > 0 && topSize > 0)
			renderer.DrawTexture(texture, new RectF(bounds.X, bounds.Y, leftSize, topSize), new Rectangle(0, 0, (int)left, (int)top), color);

		if (rightSize > 0 && topSize > 0)
			renderer.DrawTexture(texture, new RectF(bounds.Right - rightSize, bounds.Y, rightSize, topSize), new Rectangle(texture.Width - (int)right, 0, (int)right, (int)top), color);

		if (leftSize > 0 && bottomSize > 0)
			renderer.DrawTexture(texture, new RectF(bounds.X, bounds.Bottom - bottomSize, leftSize, bottomSize), new Rectangle(0, texture.Height - (int)bottom, (int)left, (int)bottom), color);

		if (rightSize > 0 && bottomSize > 0)
			renderer.DrawTexture(texture, new RectF(bounds.Right - rightSize, bounds.Bottom - bottomSize, rightSize, bottomSize), new Rectangle(texture.Width - (int)right, texture.Height - (int)bottom, (int)right, (int)bottom), color);
	}
}
