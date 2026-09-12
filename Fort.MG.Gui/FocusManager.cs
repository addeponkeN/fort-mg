using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui;

/// <summary>
/// Tracks the single keyboard-focused widget. Pure logic — no MonoGame device access,
/// so it is headless-testable. Allocations: one reusable buffer for focus traversal.
/// </summary>
public sealed class FocusManager
{
	private Widget? _root;
	private Widget? _focused;
	private readonly List<Widget> _focusables = new();

	public Widget? Focused => _focused;

	public void Attach(Widget root)
	{
		_root = root;
		if (_focused != null && !IsInTree(_focused))
			ClearFocus();
	}

	public void SetFocus(Widget? widget)
	{
		if (widget == _focused)
			return;

		if (widget == null || !widget.IsFocusable || !widget.IsVisible || !widget.IsEnabled || !IsInTree(widget))
		{
			ClearFocus();
			return;
		}

		_focused?.SetFocused(false);
		_focused = widget;
		_focused.SetFocused(true);
	}

	public void ClearFocus()
	{
		if (_focused == null)
			return;

		_focused.SetFocused(false);
		_focused = null;
	}

	public void CycleFocus(int direction)
	{
		if (_root == null)
			return;

		_focusables.Clear();
		CollectFocusables(_root, _focusables);

		if (_focusables.Count == 0)
		{
			ClearFocus();
			return;
		}

		int index = _focused != null ? _focusables.IndexOf(_focused) : -1;
		int count = _focusables.Count;
		int next = index < 0
			? (direction >= 0 ? 0 : count - 1)
			: ((index + direction) % count + count) % count;
		SetFocus(_focusables[next]);
	}

	/// <summary>Handles Tab / Enter / Space. Returns true when the key was consumed.</summary>
	public bool HandleKey(Keys key, bool shiftDown)
	{
		switch (key)
		{
			case Keys.Tab:
				CycleFocus(shiftDown ? -1 : 1);
				return true;
			case Keys.Enter:
			case Keys.Space:
				if (_focused != null)
				{
					_focused.Activate();
					return true;
				}

				return false;
			default:
				return false;
		}
	}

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

	private static void CollectFocusables(Widget widget, List<Widget> output)
	{
		if (!widget.IsVisible || !widget.IsEnabled)
			return;

		if (widget.IsFocusable)
			output.Add(widget);

		for (int i = 0; i < widget.Children.Count; i++)
			CollectFocusables(widget.Children[i], output);
	}
}
