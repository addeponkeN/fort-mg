using Microsoft.Xna.Framework;

namespace Fort.MG.Gui;

/// <summary>
/// Routes an <see cref="InputSnapshot"/> through the widget tree:
/// hover tracking, top-most-first hit testing, pointer capture, click routing,
/// scrolling and keyboard focus/text input. Pure logic — headless-testable.
/// </summary>
public sealed class InputRouter
{
	private Widget? _root;
	private Widget? _hovered;
	private Widget? _captured;

	public FocusManager Focus { get; } = new();

	public Widget? Hovered => _hovered;
	public Widget? Captured => _captured;
	public Widget? Focused => Focus.Focused;

	/// <summary>Pointer position of the last processed snapshot, in canvas (virtual) coordinates.</summary>
	public Vector2 PointerPosition { get; private set; }

	/// <summary>True when the last processed snapshot reported a left pointer press. True for one frame only.</summary>
	public bool PointerPressed { get; private set; }

	public void Attach(Widget root)
	{
		if (!ReferenceEquals(_root, root))
		{
			_root = root;
			_hovered = null;
			_captured = null;
		}

		Focus.Attach(root);
	}

	public void Process(InputSnapshot input)
	{
		if (_root == null)
			return;

		PointerPosition = input.MousePosition;
		PointerPressed = input.LeftDown;

		// A widget that left the tree (or a swapped root) must not keep hover or pointer capture.
		if (_hovered != null && !IsInTree(_hovered))
			_hovered = null;

		if (_captured != null && !IsInTree(_captured))
			_captured = null;

		var target = HitTest(_root, input.MousePosition);

		if (target != _hovered)
		{
			_hovered?.RaisePointerLeave();
			_hovered = target;
			target?.RaisePointerEnter();
		}

		if (input.LeftDown)
		{
			_captured = target;
			if (target != null)
			{
				target.RaisePointerDown(PointerButton.Left, input.MousePosition);
				if (target.IsFocusable)
					Focus.SetFocus(target);
			}
		}

		if (input.LeftUp)
		{
			if (_captured != null)
			{
				_captured.RaisePointerUp(PointerButton.Left, input.MousePosition);
				if (target == _captured)
					_captured.RaiseClick(PointerButton.Left, input.MousePosition);
				_captured = null;
			}
		}

		if (input.LeftHeld && _captured != null)
			_captured.RaisePointerDrag(PointerButton.Left, input.MousePosition);

		if (input.ScrollDelta != 0 && _hovered != null)
			_hovered.RaiseScroll(input.ScrollDelta);

		var modifiers = BuildModifiers(input);
		for (int i = 0; i < input.KeysPressed.Count; i++)
		{
			var key = input.KeysPressed[i];
			if (Focus.HandleKey(key, input.ShiftDown))
				continue;

			Focus.Focused?.RaiseKeyDown(key, modifiers);
		}

		var focused = Focus.Focused;
		if (focused != null)
		{
			for (int i = 0; i < input.TextCharacters.Count; i++)
				focused.RaiseTextInput(input.TextCharacters[i]);
		}
	}

	private static KeyModifiers BuildModifiers(InputSnapshot input)
	{
		var modifiers = KeyModifiers.None;
		if (input.ShiftDown)
			modifiers |= KeyModifiers.Shift;
		if (input.CtrlDown)
			modifiers |= KeyModifiers.Control;
		return modifiers;
	}

	/// <summary>
	/// Top-most-first hit test: children before self, last child first. Delegates to
	/// <see cref="Widget.HitTestTree"/> so widgets can clip their subtree (scroll containers) or
	/// insert a layer above the tree (<see cref="Canvas.Overlay"/>).
	/// </summary>
	public static Widget? HitTest(Widget widget, Vector2 point) => widget.HitTestTree(point);

	private bool IsInTree(Widget widget)
	{
		if (_root == null)
			return false;

		for (Widget? current = widget; current != null; current = current.Parent)
		{
			if (current == _root)
				return true;
		}

		return false;
	}
}
