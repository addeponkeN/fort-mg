using Fort.MG.EntitySystem;
using Fort.MG.Gui;
using Microsoft.Xna.Framework;

namespace Fort.MG.Editor.Panels;

/// <summary>
/// Schematic viewport for the working entity tree: each entity is drawn as a gizmo rectangle at its
/// world position/size, the selection is outlined, and clicking selects while dragging moves.
///
/// Deviation from the plan (stated rather than silently substituted): this is a 2D gizmo/bounds
/// viewport drawn into the editor canvas rather than a live textured render hosted in a dedicated
/// engine <c>Scene</c>. A second <c>Scene</c> cannot simply be drawn alongside the active one -
/// <c>SceneManager</c> owns the single active scene and <c>Scene.Draw</c> blits to the whole back
/// buffer - and driving one manually would duplicate the scene draw path and risk the "do not change
/// update/draw ordering" constraint (AI_CONTEXT.md §13). Drawing only bounds/gizmos also avoids
/// re-entering <c>SpriteBatch.Begin</c> from inside the canvas transform, which the sprite path would
/// require. Rendering real sprites in the viewport is a natural follow-up.
/// </summary>
public sealed class EditorPreview : Container
{
	private const float MinExtent = 4f;

	private readonly EntityEditorSession _session;
	private readonly List<Entity> _buffer = new();

	private Entity? _dragging;
	private Vector2 _dragLast;
	private bool _dragMoved;

	public EditorPreview(EntityEditorSession session, Vector2 position, Vector2 size)
	{
		_session = session;
		Position = position;
		Size = size;
		BackgroundColor = new Color(18, 18, 22, 255);
		BorderColor = Color.DimGray;
	}

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left)
			return;

		var hit = EntityAt(position);
		if (hit != null)
			_session.Select(hit);

		_dragging = hit;
		_dragLast = position;
		_dragMoved = false;
	}

	protected override void OnPointerDrag(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left || _dragging == null)
			return;

		var delta = position - _dragLast;
		if (delta == Vector2.Zero)
			return;

		// Position3 converts world -> local against the parent, so dragging a child moves it
		// correctly relative to its parent.
		_dragging.Transform.Position3 += new Vector3(delta.X, delta.Y, 0f);
		_dragLast = position;
		_dragMoved = true;
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		if (button != PointerButton.Left)
			return;

		// One undo entry per drag rather than one per mouse-move.
		if (_dragging != null && _dragMoved)
			_session.Commit();

		_dragging = null;
		_dragMoved = false;
	}

	public override void Draw(GuiRenderer renderer)
	{
		// Paints the background and the border; the preview has no children.
		base.Draw(renderer);

		if (!IsVisible)
			return;

		var root = _session.Root;
		if (root == null)
			return;

		// Reused buffer: no per-frame allocation in the draw path (AI_CONTEXT.md §15).
		EntityEditorSession.FlattenInto(root, _buffer);

		for (var i = 0; i < _buffer.Count; i++)
		{
			var entity = _buffer[i];
			var rect = EntityRect(entity);

			if (ReferenceEquals(entity, _session.SelectedEntity))
			{
				var highlight = rect;
				highlight.Inflate(2, 2);
				renderer.DrawRectBorder(highlight, Color.Orange, 1f);
			}

			renderer.DrawRectBorder(rect, Color.SteelBlue, 1f);
		}
	}

	/// <summary>Gizmo rectangle for an entity, in canvas coordinates.</summary>
	private RectF EntityRect(Entity entity)
	{
		var world = entity.Transform.Position;
		var size = entity.Transform.Size;

		return new RectF(
			Bounds.X + world.X,
			Bounds.Y + world.Y,
			Math.Max(size.X, MinExtent),
			Math.Max(size.Y, MinExtent));
	}

	/// <summary>Topmost entity whose gizmo contains <paramref name="point"/> (last one wins).</summary>
	private Entity? EntityAt(Vector2 point)
	{
		var root = _session.Root;
		if (root == null)
			return null;

		Entity? found = null;
		EntityEditorSession.FlattenInto(root, _buffer);

		for (var i = 0; i < _buffer.Count; i++)
		{
			if (EntityRect(_buffer[i]).Contains(point))
				found = _buffer[i];
		}

		return found;
	}
}
