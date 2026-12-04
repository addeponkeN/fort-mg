using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui.Tests;

/// <summary>Keyboard focus: single owner, Tab cycling with wrap-around, Enter/Space activation.</summary>
internal static class FocusTests
{
	public static void Register()
	{
		TestRunner.Add("Focus: SetFocus marks the previous widget as unfocused", FocusMovesBetweenWidgets);
		TestRunner.Add("Focus: a non-focusable widget cannot take focus", NonFocusableIsRejected);
		TestRunner.Add("Focus: a widget outside the tree cannot take focus", OutOfTreeIsRejected);
		TestRunner.Add("Focus: Attach drops focus that is no longer in the tree", AttachDropsStaleFocus);
		TestRunner.Add("Focus: CycleFocus walks forward and wraps around", CycleForwardWraps);
		TestRunner.Add("Focus: CycleFocus walks backward and wraps around", CycleBackwardWraps);
		TestRunner.Add("Focus: Tab and Shift+Tab drive the cycle and are consumed", TabDrivesCycle);
		TestRunner.Add("Focus: hidden or disabled widgets are skipped by Tab", HiddenOrDisabledSkipped);
		TestRunner.Add("Focus: Enter/Space activates the focused widget", EnterAndSpaceActivate);
		TestRunner.Add("Focus: Enter/Space without focus is not consumed", EnterWithoutFocus);
		TestRunner.Add("Focus: cycling with no focusable widget clears focus", CycleWithoutFocusables);
	}

	private static (Panel Root, TestWidget A, TestWidget B, TestWidget C, FocusManager Focus) BuildTree()
	{
		var root = new Panel();
		var a = new TestWidget { IsFocusable = true };
		var b = new TestWidget { IsFocusable = true };
		var c = new TestWidget { IsFocusable = true };
		root.Children.Add(a);
		root.Children.Add(b);
		root.Children.Add(c);

		var focus = new FocusManager();
		focus.Attach(root);
		return (root, a, b, c, focus);
	}

	private static void FocusMovesBetweenWidgets()
	{
		var (_, a, b, _, focus) = BuildTree();

		focus.SetFocus(a);
		Assert.Same(a, focus.Focused);
		Assert.True(a.IsFocused);
		Assert.Equal(1, a.FocusGainedCount);

		focus.SetFocus(b);
		Assert.Same(b, focus.Focused);
		Assert.False(a.IsFocused);
		Assert.Equal(1, a.FocusLostCount);
		Assert.True(b.IsFocused);

		focus.SetFocus(b); // idempotent
		Assert.Equal(1, b.FocusGainedCount);

		focus.ClearFocus();
		Assert.Null(focus.Focused);
		Assert.Equal(1, b.FocusLostCount);
	}

	private static void NonFocusableIsRejected()
	{
		var root = new Panel();
		var focusable = new TestWidget { IsFocusable = true };
		var plain = new TestWidget();
		root.Children.Add(focusable);
		root.Children.Add(plain);
		var focus = new FocusManager();
		focus.Attach(root);

		focus.SetFocus(focusable);
		Assert.Same(focusable, focus.Focused);

		focus.SetFocus(plain);
		Assert.Null(focus.Focused);
	}

	private static void OutOfTreeIsRejected()
	{
		var (_, a, _, _, focus) = BuildTree();
		var orphan = new TestWidget { IsFocusable = true };

		focus.SetFocus(a);
		focus.SetFocus(orphan);

		Assert.Null(focus.Focused);
	}

	private static void AttachDropsStaleFocus()
	{
		var (root, a, _, _, focus) = BuildTree();
		focus.SetFocus(a);

		root.Children.Remove(a);
		focus.Attach(root);

		Assert.Null(focus.Focused);
		Assert.False(a.IsFocused);
	}

	private static void CycleForwardWraps()
	{
		var (_, a, b, c, focus) = BuildTree();

		focus.CycleFocus(1);
		Assert.Same(a, focus.Focused);

		focus.CycleFocus(1);
		Assert.Same(b, focus.Focused);

		focus.CycleFocus(1);
		Assert.Same(c, focus.Focused);

		focus.CycleFocus(1);
		Assert.Same(a, focus.Focused, "forward cycling wraps back to the first widget");
	}

	private static void CycleBackwardWraps()
	{
		var (_, a, b, c, focus) = BuildTree();

		focus.CycleFocus(-1);
		Assert.Same(c, focus.Focused, "backward cycling from no focus starts at the last widget");

		focus.CycleFocus(-1);
		Assert.Same(b, focus.Focused, "backward cycling steps to the previous widget");

		focus.CycleFocus(-1);
		Assert.Same(a, focus.Focused);

		focus.CycleFocus(-1);
		Assert.Same(c, focus.Focused, "backward cycling wraps from the first widget to the last");
	}

	private static void TabDrivesCycle()
	{
		var (_, a, b, _, focus) = BuildTree();
		focus.SetFocus(a);

		Assert.True(focus.HandleKey(Keys.Tab, false), "Tab must be consumed");
		Assert.Same(b, focus.Focused);

		Assert.True(focus.HandleKey(Keys.Tab, true), "Shift+Tab must be consumed");
		Assert.Same(a, focus.Focused);
	}

	private static void HiddenOrDisabledSkipped()
	{
		var root = new Panel();
		var visible = new TestWidget { IsFocusable = true };
		var hidden = new TestWidget { IsFocusable = true, IsVisible = false };
		var disabled = new TestWidget { IsFocusable = true, IsEnabled = false };
		root.Children.Add(visible);
		root.Children.Add(hidden);
		root.Children.Add(disabled);
		var focus = new FocusManager();
		focus.Attach(root);

		focus.CycleFocus(1);
		Assert.Same(visible, focus.Focused);

		focus.CycleFocus(1);
		Assert.Same(visible, focus.Focused, "only the visible, enabled widget is reachable");

		focus.SetFocus(hidden);
		Assert.Null(focus.Focused);

		focus.SetFocus(disabled);
		Assert.Null(focus.Focused);
	}

	private static void EnterAndSpaceActivate()
	{
		var (_, a, _, _, focus) = BuildTree();
		focus.SetFocus(a);

		Assert.True(focus.HandleKey(Keys.Enter, false));
		Assert.True(focus.HandleKey(Keys.Space, false));
		Assert.Equal(2, a.ActivateCount);
	}

	private static void EnterWithoutFocus()
	{
		var (_, _, _, _, focus) = BuildTree();

		Assert.False(focus.HandleKey(Keys.Enter, false), "Enter must not be consumed when nothing is focused");
		Assert.False(focus.HandleKey(Keys.Space, false));
	}

	private static void CycleWithoutFocusables()
	{
		var root = new Panel();
		root.Children.Add(new TestWidget());
		var focus = new FocusManager();
		focus.Attach(root);

		focus.CycleFocus(1);
		Assert.Null(focus.Focused);
	}
}
