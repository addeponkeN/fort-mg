using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui;

/// <summary>
/// Per-frame input state, in canvas (virtual) coordinates. Built by <see cref="Canvas"/>
/// from the static <see cref="Fort.MG.Input"/> and consumed by <see cref="InputRouter"/>.
/// Headless tests can construct this directly.
/// </summary>
public sealed class InputSnapshot
{
	public Vector2 MousePosition;

	public bool LeftDown;
	public bool LeftUp;
	public bool LeftHeld;

	public bool RightDown;
	public bool RightUp;
	public bool RightHeld;

	/// <summary>
	/// Wheel delta for this frame, in the MonoGame convention: positive is one notch up. Widgets treat a
	/// positive delta as "scrolling back" (see <see cref="ScrollContainer.OnScroll"/>).
	/// </summary>
	public int ScrollDelta;

	public bool ShiftDown;
	public bool CtrlDown;

	/// <summary>Keys that went down this frame. Reused by the canvas; do not keep a reference.</summary>
	public List<Keys> KeysPressed { get; } = new();

	/// <summary>Characters typed this frame. Reused by the canvas; do not keep a reference.</summary>
	public List<char> TextCharacters { get; } = new();
}
