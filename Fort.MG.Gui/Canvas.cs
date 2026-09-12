using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui;

/// <summary>
/// Root widget and orchestration point: owns input routing, focus, layout and rendering
/// for a virtual resolution. The tree renders through one <see cref="GuiRenderer"/> with
/// the virtual-viewport transform; widgets never touch SpriteBatch themselves.
/// </summary>
public class Canvas : Panel
{
	private readonly InputRouter _router = new();
	private readonly InputSnapshot _snapshot = new();
	private readonly List<char> _textInput = new();
	private readonly Panel _overlay = new();
	private GuiRenderer? _renderer;
	private bool _layoutDirty = true;
	private bool _disposed;

	public Canvas(int virtualWidth = 1280, int virtualHeight = 720)
	{
		VirtualWidth = Math.Max(1, virtualWidth);
		VirtualHeight = Math.Max(1, virtualHeight);
		Input.OnTextInput += OnTextInput;

		// The overlay is deliberately not a member of Children: it draws above the tree, hit-tests
		// first and carries no size of its own (its children are absolutely positioned).
		_overlay._parent = this;
		_overlay.Name = "Overlay";
	}

	public int VirtualWidth { get; }
	public int VirtualHeight { get; }

	public new Theme Theme { get; } = new();
	public GuiResources Resources { get; } = new();
	public FocusManager Focus => _router.Focus;
	public InputRouter Router => _router;
	public Widget? Hovered => _router.Hovered;
	public Widget? Focused => _router.Focused;
	public Vector2 MousePosition => Input.MouseTransformedPos(TransformMatrix);

	public bool DebugDraw { get; set; }

	/// <summary>
	/// Hosts widgets that must draw above the tree and hit-test first — popups such as
	/// <see cref="Dropdown"/>, and a natural home for future tooltips and context menus.
	/// Children are positioned absolutely; the overlay itself has no size and is not a hit target.
	/// </summary>
	public Panel Overlay => _overlay;

	/// <summary>Convenience: the single root child. Setting it replaces previous children.</summary>
	public Widget? Content
	{
		get => Children.Count > 0 ? Children[0] : null;
		set
		{
			if (ReferenceEquals(Content, value))
				return;

			if (Children.Count > 0)
				Children.RemoveAt(0);

			if (value != null)
				Children.Add(value);
		}
	}

	public Matrix TransformMatrix
	{
		get
		{
			int screenWidth = Screen.Width;
			int screenHeight = Screen.Height;
			if (screenWidth <= 0 || screenHeight <= 0)
				return Matrix.Identity;

			return Matrix.CreateScale(
				screenWidth / (float)VirtualWidth,
				screenHeight / (float)VirtualHeight,
				1f);
		}
	}

	public override void InvalidateMeasure()
	{
		base.InvalidateMeasure();
		_layoutDirty = true;
	}

	/// <summary>
	/// An arrange-only change (a moved window, a scroll offset, a popup position) has to re-run layout
	/// too, otherwise <see cref="Update"/> would never arrange it into place.
	/// </summary>
	public override void InvalidateArrange()
	{
		base.InvalidateArrange();
		_layoutDirty = true;
	}

	/// <summary>Overlay children (popups) are hit-tested before the widget tree.</summary>
	public override Widget? HitTestTree(Vector2 point) =>
		_overlay.HitTestTree(point) ?? base.HitTestTree(point);

	/// <summary>Updates layout (when dirty), input routing and widget updates.</summary>
	public void Update(GameTime gameTime)
	{
		if (!IsVisible || _disposed)
			return;

		if (_layoutDirty)
			PerformLayout();

		BuildSnapshot();
		_router.Attach(this);
		_router.Process(_snapshot);

		float delta = (float)gameTime.ElapsedGameTime.TotalSeconds;
		UpdateTree(delta);
		_overlay.UpdateTree(delta);

		// Input and Update may both change layout (opening a popup, dragging a window, edited text),
		// so let them have one more pass before this frame draws.
		if (_layoutDirty)
			PerformLayout();
	}

	/// <summary>Renders the whole tree in one batch, then the overlay on top of it.</summary>
	public void Draw()
	{
		if (!IsVisible || _disposed)
			return;

		_renderer ??= new GuiRenderer(Graphics.SpriteBatch);

		_renderer.Begin(TransformMatrix);
		base.Draw(_renderer);
		_overlay.Draw(_renderer);
		if (DebugDraw)
		{
			DrawDebugTree(this, _renderer);
			DrawDebugTree(_overlay, _renderer);
		}
		_renderer.End();
	}

	internal void PerformLayout()
	{
		// Cleared before the passes run: a widget that invalidates layout while it is being arranged
		// (a popup re-measuring itself against its button) then still gets a pass in this frame.
		_layoutDirty = false;

		Measure(new Vector2(VirtualWidth, VirtualHeight));
		Arrange(new RectF(0, 0, VirtualWidth, VirtualHeight));

		// The overlay is measured with the full canvas but arranged at zero size: its children carry
		// explicit positions anyway, and a zero-sized overlay never swallows pointer input.
		_overlay.Measure(new Vector2(VirtualWidth, VirtualHeight));
		_overlay.Arrange(default);
	}

	internal void ProcessInput(InputSnapshot snapshot)
	{
		_router.Attach(this);
		_router.Process(snapshot);
	}

	protected override void ArrangeOverride(RectF final)
	{
		// A single root child fills the canvas unless it has an explicit size.
		if (Children.Count == 1 && Children[0].Size == null)
		{
			Children[0].Arrange(new RectF(0, 0, final.Width, final.Height));
			return;
		}

		base.ArrangeOverride(final);
	}

	private void BuildSnapshot()
	{
		_snapshot.MousePosition = Input.MouseTransformedPos(TransformMatrix);
		_snapshot.LeftDown = Input.LeftClick;
		_snapshot.LeftUp = Input.LeftRelease;
		_snapshot.LeftHeld = Input.LeftHold;
		_snapshot.RightDown = Input.RightClick;
		_snapshot.RightUp = Input.RightRelease;
		_snapshot.RightHeld = Input.RightHold;
		_snapshot.ScrollDelta = Input.ScrollValue - Input.ScrollValueOld;
		_snapshot.ShiftDown = Input.ShiftDown;
		_snapshot.CtrlDown = Input.CtrlDown;

		_snapshot.KeysPressed.Clear();
		var current = Input.KeyState;
		var previous = Input.KeyStateOld;
		for (int i = 1; i < 256; i++)
		{
			var key = (Keys)i;
			if (current.IsKeyDown(key) && previous.IsKeyUp(key))
				_snapshot.KeysPressed.Add(key);
		}

		_snapshot.TextCharacters.Clear();
		_snapshot.TextCharacters.AddRange(_textInput);
		_textInput.Clear();
	}

	private void OnTextInput(TextInputEventArgs e)
	{
		if (!_disposed && e.Character != '\0' && e.Character != '\r' && e.Character != '\n')
			_textInput.Add(e.Character);
	}

	private static void DrawDebugTree(Widget widget, GuiRenderer renderer)
	{
		if (widget is not Fort.MG.Gui.Canvas)
			renderer.DrawRectBorder(widget.Bounds, Color.MonoGameOrange, 1f);

		for (int i = 0; i < widget.Children.Count; i++)
		{
			var child = widget.Children[i];
			if (child.IsVisible)
				DrawDebugTree(child, renderer);
		}
	}

	public void Dispose()
	{
		if (_disposed)
			return;

		_disposed = true;
		Input.OnTextInput -= OnTextInput;
		_renderer?.Dispose();
		Resources.Dispose();
	}
}
