using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Fort.MG.Gui;

public enum ImageStretch
{
	/// <summary>Draw at the texture's native size, positioned inside the bounds.</summary>
	None,

	/// <summary>Stretch to fill the bounds, ignoring the aspect ratio.</summary>
	Fill,

	/// <summary>Fit inside the bounds, preserving the aspect ratio.</summary>
	Uniform,

	/// <summary>Fill the bounds, preserving the aspect ratio (clipped to the bounds).</summary>
	UniformToFill,
}

/// <summary>Draws a texture. Non-interactive by default — set <see cref="Widget.IsHitTestVisible"/> to make it clickable.</summary>
public class Image : Widget
{
	private Texture2D? _texture;
	private ImageStretch _stretch = ImageStretch.None;

	public Image()
	{
		IsHitTestVisible = false;
	}

	public Texture2D? Texture
	{
		get => _texture;
		set
		{
			if (!ReferenceEquals(_texture, value))
			{
				_texture = value;
				InvalidateMeasure();
			}
		}
	}

	public Rectangle? SourceRectangle { get; set; }

	public Color Tint { get; set; } = Color.White;

	public ImageStretch Stretch
	{
		get => _stretch;
		set
		{
			if (_stretch != value)
			{
				_stretch = value;
				InvalidateMeasure();
			}
		}
	}

	private Vector2 SourceSize => SourceRectangle is { } source
		? new Vector2(source.Width, source.Height)
		: _texture == null ? Vector2.Zero : new Vector2(_texture.Width, _texture.Height);

	protected override Vector2 MeasureOverride(Vector2 available) => SourceSize;

	public override void Draw(GuiRenderer renderer)
	{
		if (_texture == null || Bounds.Width <= 0 || Bounds.Height <= 0)
			return;

		// UniformToFill may overflow the bounds; clip so it never bleeds into siblings.
		bool clip = _stretch == ImageStretch.UniformToFill;
		if (clip)
			renderer.PushClip(Bounds);

		renderer.DrawTexture(_texture, DestinationRect(), SourceRectangle, Tint);

		if (clip)
			renderer.PopClip();
	}

	private RectF DestinationRect()
	{
		var source = SourceSize;
		if (source.X <= 0 || source.Y <= 0 || _stretch == ImageStretch.Fill)
			return Bounds;

		float scale = _stretch switch
		{
			ImageStretch.Uniform => MathF.Min(Bounds.Width / source.X, Bounds.Height / source.Y),
			ImageStretch.UniformToFill => MathF.Max(Bounds.Width / source.X, Bounds.Height / source.Y),
			_ => 1f,
		};

		var size = source * scale;
		return new RectF(
			Bounds.X + (Bounds.Width - size.X) * 0.5f,
			Bounds.Y + (Bounds.Height - size.Y) * 0.5f,
			size.X,
			size.Y);
	}
}
