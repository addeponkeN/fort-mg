using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui.Tests;

/// <summary>
/// Records every input/lifecycle callback the router and focus manager raise, and lets a
/// test control the measure result. Used instead of a widget that needs a live canvas.
/// </summary>
internal sealed class TestWidget : Widget
{
	public Vector2 Measured;

	public int EnterCount;
	public int LeaveCount;
	public int DownCount;
	public int UpCount;
	public int DragCount;
	public int ClickCount;
	public int ScrollTotal;
	public int KeyCount;
	public int TextCount;
	public int ActivateCount;
	public int FocusGainedCount;
	public int FocusLostCount;
	public int AddedToTreeCount;
	public int RemovedFromTreeCount;

	public Vector2 LastPointerPosition;
	public PointerButton LastPointerButton;
	public Keys LastKey;
	public KeyModifiers LastKeyModifiers;
	public char LastCharacter;
	public bool LastFocused;

	protected override Vector2 MeasureOverride(Vector2 available) => Measured;

	protected override void OnPointerEnter() => EnterCount++;

	protected override void OnPointerLeave() => LeaveCount++;

	protected override void OnPointerDown(PointerButton button, Vector2 position)
	{
		DownCount++;
		LastPointerButton = button;
		LastPointerPosition = position;
	}

	protected override void OnPointerUp(PointerButton button, Vector2 position)
	{
		UpCount++;
		LastPointerButton = button;
		LastPointerPosition = position;
	}

	protected override void OnPointerDrag(PointerButton button, Vector2 position)
	{
		DragCount++;
		LastPointerButton = button;
		LastPointerPosition = position;
	}

	protected override void OnClick(PointerButton button, Vector2 position)
	{
		ClickCount++;
		base.OnClick(button, position);
	}

	protected override void OnScroll(int delta) => ScrollTotal += delta;

	protected override void OnKeyDown(Keys key, KeyModifiers modifiers)
	{
		KeyCount++;
		LastKey = key;
		LastKeyModifiers = modifiers;
	}

	protected override void OnTextInput(char character)
	{
		TextCount++;
		LastCharacter = character;
	}

	public override void OnFocusChanged(bool focused)
	{
		LastFocused = focused;
		if (focused)
			FocusGainedCount++;
		else
			FocusLostCount++;
	}

	public override void Activate() => ActivateCount++;

	public override void AddedToTree() => AddedToTreeCount++;

	public override void RemovedFromTree() => RemovedFromTreeCount++;
}

internal static class Snapshots
{
	/// <summary>A snapshot with the pointer at <paramref name="position"/> and nothing pressed.</summary>
	public static InputSnapshot At(float x, float y) => new()
	{
		MousePosition = new Vector2(x, y),
	};

	public static InputSnapshot LeftDown(float x, float y) => new()
	{
		MousePosition = new Vector2(x, y),
		LeftDown = true,
	};

	public static InputSnapshot LeftUp(float x, float y) => new()
	{
		MousePosition = new Vector2(x, y),
		LeftUp = true,
	};

	public static InputSnapshot LeftHeld(float x, float y) => new()
	{
		MousePosition = new Vector2(x, y),
		LeftHeld = true,
	};
}
