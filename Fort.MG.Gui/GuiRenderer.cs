using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Fort.MG.Gui;

/// <summary>
/// The single render context owned by <see cref="Canvas"/>. It owns SpriteBatch
/// Begin/End, the viewport transform and a scissor clip stack. Widgets never touch
/// SpriteBatch directly — they only issue calls through this object.
/// </summary>
public sealed class GuiRenderer : IDisposable
{
	private readonly SpriteBatch _batch;
	private readonly RasterizerState _scissorRasterizer;
	private readonly Stack<Rectangle> _scissorStack = new();
	private Texture2D? _whitePixel;
	private Matrix _transform = Matrix.Identity;
	private bool _begun;

	public GuiRenderer(SpriteBatch batch)
	{
		_batch = batch;
		_scissorRasterizer = new RasterizerState
		{
			ScissorTestEnable = true,
			CullMode = CullMode.None,
		};
	}

	public SpriteBatch Batch => _batch;
	public GraphicsDevice GraphicsDevice => _batch.GraphicsDevice;
	public Matrix Transform => _transform;

	public Texture2D WhitePixel => _whitePixel ??= CreateWhitePixel();

	private Texture2D CreateWhitePixel()
	{
		var texture = new Texture2D(GraphicsDevice, 1, 1);
		texture.SetData([Color.White]);
		return texture;
	}

	public void Begin(Matrix transform)
	{
		if (_begun)
			throw new InvalidOperationException("GuiRenderer.Begin called twice without End.");

		_transform = transform;
		_batch.Begin(
			SpriteSortMode.Deferred,
			BlendState.AlphaBlend,
			SamplerState.PointClamp,
			DepthStencilState.None,
			_scissorRasterizer,
			null,
			transform);
		_begun = true;
		ApplyScissor();
	}

	public void End()
	{
		if (!_begun)
			throw new InvalidOperationException("GuiRenderer.End called without Begin.");

		_batch.End();
		_begun = false;

		// An unbalanced PushClip must not leak into the next Begin.
		_scissorStack.Clear();
		GraphicsDevice.ScissorRectangle = GraphicsDevice.Viewport.Bounds;
	}

	// ----- primitives --------------------------------------------------------

	public void DrawRect(RectF rect, Color color) =>
		_batch.Draw(WhitePixel, rect.ToRectangle(), color);

	public void DrawTexture(Texture2D texture, RectF destination, Color color) =>
		_batch.Draw(texture, destination.ToRectangle(), color);

	public void DrawTexture(Texture2D texture, RectF destination, Rectangle? source, Color color)
	{
		if (source.HasValue)
			_batch.Draw(texture, destination.ToRectangle(), source.Value, color);
		else
			_batch.Draw(texture, destination.ToRectangle(), color);
	}

	public void DrawText(SpriteFontBase font, string text, Vector2 position, Color color) =>
		font.DrawText(_batch, text, position, color);

	public Vector2 MeasureText(SpriteFontBase font, string text) => font.MeasureString(text);

	/// <summary>Draws a line segment of the given thickness between two points.</summary>
	public void DrawLine(Vector2 start, Vector2 end, Color color, float thickness = 1f)
	{
		var delta = end - start;
		float length = delta.Length();
		if (length <= 0f || thickness <= 0f)
			return;

		_batch.Draw(
			WhitePixel,
			start,
			null,
			color,
			MathF.Atan2(delta.Y, delta.X),
			new Vector2(0f, 0.5f),
			new Vector2(length, thickness),
			SpriteEffects.None,
			0f);
	}

	public void DrawRectBorder(RectF rect, Color color, float thickness = 1f)
	{
		DrawRect(new RectF(rect.X, rect.Y, rect.Width, thickness), color);
		DrawRect(new RectF(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
		DrawRect(new RectF(rect.X, rect.Y, thickness, rect.Height), color);
		DrawRect(new RectF(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
	}

	// ----- clipping ----------------------------------------------------------

	public void PushClip(RectF virtualRect)
	{
		var topLeft = Vector2.Transform(new Vector2(virtualRect.X, virtualRect.Y), _transform);
		var bottomRight = Vector2.Transform(new Vector2(virtualRect.Right, virtualRect.Bottom), _transform);

		int x = (int)MathF.Floor(MathF.Min(topLeft.X, bottomRight.X));
		int y = (int)MathF.Floor(MathF.Min(topLeft.Y, bottomRight.Y));
		int right = (int)MathF.Ceiling(MathF.Max(topLeft.X, bottomRight.X));
		int bottom = (int)MathF.Ceiling(MathF.Max(topLeft.Y, bottomRight.Y));

		var screen = new Rectangle(x, y, Math.Max(0, right - x), Math.Max(0, bottom - y));

		if (_scissorStack.Count > 0)
			screen = Rectangle.Intersect(_scissorStack.Peek(), screen);

		_scissorStack.Push(screen);
		ApplyScissor();
	}

	public void PopClip()
	{
		if (_scissorStack.Count == 0)
			return;

		_scissorStack.Pop();
		ApplyScissor();
	}

	private void ApplyScissor()
	{
		if (!_begun)
			return;

		GraphicsDevice.ScissorRectangle = _scissorStack.Count > 0
			? _scissorStack.Peek()
			: GraphicsDevice.Viewport.Bounds;
	}

	public void Dispose()
	{
		_scissorRasterizer.Dispose();
		_whitePixel?.Dispose();
	}
}
