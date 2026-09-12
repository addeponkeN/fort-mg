using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Gui.Tests;

/// <summary>
/// End-to-end input routing through a headless <see cref="Canvas"/>: layout, top-most-first
/// hit testing, hover, pointer capture, clicks, drag, scroll and keyboard/text routing.
/// </summary>
internal static class InputRoutingTests
{
	public static void Register()
	{
		TestRunner.Add("Canvas: PerformLayout fills the canvas and places a sized root child", LayoutPlacesSizedChild);
		TestRunner.Add("Canvas: an unsized root child fills the virtual viewport", UnsizedRootFillsViewport);
		TestRunner.Add("Router: hover enter/leave follows the pointer", HoverEnterAndLeave);
		TestRunner.Add("Router: the topmost overlapping sibling wins the hit test", TopmostSiblingWins);
		TestRunner.Add("Router: invisible, disabled and hit-test-invisible widgets are skipped", UnhittableWidgetsSkipped);
		TestRunner.Add("Router: click inside captures, focuses and clicks on release inside", ClickInsideReleasesInside);
		TestRunner.Add("Router: release outside the captured widget does not click", ReleaseOutsideDoesNotClick);
		TestRunner.Add("Router: LeftHeld drags the captured widget", DragWhileCaptured);
		TestRunner.Add("Router: scroll goes to the hovered widget", ScrollGoesToHovered);
		TestRunner.Add("Router: keys go to the focused widget, Tab is consumed by focus", KeysGoToFocused);
		TestRunner.Add("Router: text input goes to the focused widget only", TextGoesToFocused);
		TestRunner.Add("Router: input with no hover or focus is a no-op", NoTargetIsSafe);
	}

	/// <summary>A 200x200 canvas with one 50x50 interactive widget at (10, 10).</summary>
	private static (Canvas Canvas, TestWidget Widget) CanvasWithWidget(bool focusable = true)
	{
		var canvas = new Canvas(200, 200);
		var widget = new TestWidget
		{
			Size = new Vector2(50, 50),
			Position = new Vector2(10, 10),
			IsFocusable = focusable,
		};
		canvas.Content = widget;
		canvas.PerformLayout();
		return (canvas, widget);
	}

	private static void LayoutPlacesSizedChild()
	{
		var (canvas, widget) = CanvasWithWidget();

		Assert.Equal(new RectF(0, 0, 200, 200), canvas.Bounds);
		Assert.Equal(new RectF(10, 10, 50, 50), widget.Bounds);

		canvas.Dispose();
	}

	private static void UnsizedRootFillsViewport()
	{
		var canvas = new Canvas(320, 180);
		var content = new Panel();
		canvas.Content = content;
		canvas.PerformLayout();

		Assert.Equal(new RectF(0, 0, 320, 180), content.Bounds);

		canvas.Dispose();
	}

	private static void HoverEnterAndLeave()
	{
		var (canvas, widget) = CanvasWithWidget();

		canvas.ProcessInput(Snapshots.At(20, 20));
		Assert.Same(widget, canvas.Hovered);
		Assert.Equal(1, widget.EnterCount);

		canvas.ProcessInput(Snapshots.At(20, 20));
		Assert.Equal(1, widget.EnterCount, "staying on the same widget does not re-enter");

		canvas.ProcessInput(Snapshots.At(120, 120));
		Assert.Same(canvas, canvas.Hovered, "the empty canvas area is the hover target");
		Assert.Equal(1, widget.LeaveCount);

		canvas.ProcessInput(Snapshots.At(120, 120));
		Assert.Equal(1, widget.LeaveCount);

		canvas.Dispose();
	}

	private static void TopmostSiblingWins()
	{
		var canvas = new Canvas(200, 200);
		var root = new Panel();
		var lower = new TestWidget { Size = new Vector2(60, 60), Position = new Vector2(10, 10) };
		var upper = new TestWidget { Size = new Vector2(60, 60), Position = new Vector2(10, 10) };
		root.Children.Add(lower);
		root.Children.Add(upper);
		canvas.Content = root;
		canvas.PerformLayout();

		canvas.ProcessInput(Snapshots.At(20, 20));

		Assert.Same(upper, canvas.Hovered);
		Assert.Equal(0, lower.EnterCount);
		Assert.Equal(1, upper.EnterCount);

		canvas.Dispose();
	}

	private static void UnhittableWidgetsSkipped()
	{
		var (canvas, widget) = CanvasWithWidget();

		widget.IsVisible = false;
		canvas.ProcessInput(Snapshots.At(20, 20));
		Assert.Same(canvas, canvas.Hovered, "an invisible widget is not a hit target");

		widget.IsVisible = true;
		widget.IsHitTestVisible = false;
		canvas.ProcessInput(Snapshots.At(20, 20));
		Assert.Same(canvas, canvas.Hovered, "IsHitTestVisible=false removes the widget from hit testing");

		widget.IsHitTestVisible = true;
		widget.IsEnabled = false;
		canvas.ProcessInput(Snapshots.At(20, 20));
		Assert.Same(canvas, canvas.Hovered, "a disabled widget is not a hit target");

		canvas.Dispose();
	}

	private static void ClickInsideReleasesInside()
	{
		var (canvas, widget) = CanvasWithWidget();
		int clicked = 0;
		widget.Clicked += () => clicked++;

		canvas.ProcessInput(Snapshots.At(20, 20));
		canvas.ProcessInput(Snapshots.LeftDown(20, 20));

		Assert.Equal(1, widget.DownCount);
		Assert.Equal(PointerButton.Left, widget.LastPointerButton);
		Assert.Equal(new Vector2(20, 20), widget.LastPointerPosition);
		Assert.Same(widget, canvas.Router.Captured, "the pointer is captured by the widget under it");
		Assert.Same(widget, canvas.Focused, "a focusable widget takes focus on pointer down");

		canvas.ProcessInput(Snapshots.LeftUp(20, 20));

		Assert.Equal(1, widget.UpCount);
		Assert.Equal(1, widget.ClickCount);
		Assert.Equal(1, clicked);
		Assert.Null(canvas.Router.Captured);

		canvas.Dispose();
	}

	private static void ReleaseOutsideDoesNotClick()
	{
		var (canvas, widget) = CanvasWithWidget();
		int clicked = 0;
		widget.Clicked += () => clicked++;

		canvas.ProcessInput(Snapshots.LeftDown(20, 20));
		canvas.ProcessInput(Snapshots.LeftUp(120, 120));

		Assert.Equal(1, widget.UpCount, "the captured widget still sees the release");
		Assert.Equal(0, widget.ClickCount, "but a release outside cancels the click");
		Assert.Equal(0, clicked);
		Assert.Null(canvas.Router.Captured);

		canvas.Dispose();
	}

	private static void DragWhileCaptured()
	{
		var (canvas, widget) = CanvasWithWidget();

		canvas.ProcessInput(Snapshots.LeftDown(20, 20));
		canvas.ProcessInput(Snapshots.LeftHeld(30, 30));
		canvas.ProcessInput(Snapshots.LeftHeld(40, 40));

		Assert.Equal(2, widget.DragCount);
		Assert.Equal(new Vector2(40, 40), widget.LastPointerPosition);

		canvas.Dispose();
	}

	private static void ScrollGoesToHovered()
	{
		var (canvas, widget) = CanvasWithWidget();

		canvas.ProcessInput(Snapshots.At(20, 20));
		canvas.ProcessInput(new InputSnapshot { MousePosition = new Vector2(20, 20), ScrollDelta = 3 });
		canvas.ProcessInput(new InputSnapshot { MousePosition = new Vector2(20, 20), ScrollDelta = -1 });

		Assert.Equal(2, widget.ScrollTotal);

		canvas.ProcessInput(new InputSnapshot { MousePosition = new Vector2(120, 120), ScrollDelta = 5 });
		Assert.Equal(2, widget.ScrollTotal, "scrolling outside the widget does not reach it");

		canvas.Dispose();
	}

	private static void KeysGoToFocused()
	{
		var canvas = new Canvas(200, 200);
		var root = new Panel();
		var a = new TestWidget { Size = new Vector2(50, 50), Position = new Vector2(10, 10), IsFocusable = true };
		var b = new TestWidget { Size = new Vector2(50, 50), Position = new Vector2(80, 10), IsFocusable = true };
		root.Children.Add(a);
		root.Children.Add(b);
		canvas.Content = root;
		canvas.PerformLayout();

		canvas.ProcessInput(Snapshots.At(20, 20));
		canvas.ProcessInput(Snapshots.LeftDown(20, 20));
		canvas.ProcessInput(Snapshots.LeftUp(20, 20));
		Assert.Same(a, canvas.Focused);

		var keyed = Snapshots.At(20, 20);
		keyed.KeysPressed.Add(Keys.A);
		canvas.ProcessInput(keyed);

		Assert.Equal(1, a.KeyCount);
		Assert.Equal(Keys.A, a.LastKey);
		Assert.Equal(0, b.KeyCount);

		var tabbed = Snapshots.At(20, 20);
		tabbed.KeysPressed.Add(Keys.Tab);
		canvas.ProcessInput(tabbed);

		Assert.Same(b, canvas.Focused, "Tab cycles focus");
		Assert.Equal(1, a.KeyCount, "Tab is consumed by the focus manager, not delivered as a key press");

		canvas.Dispose();
	}

	private static void TextGoesToFocused()
	{
		var (canvas, widget) = CanvasWithWidget();

		canvas.ProcessInput(Snapshots.At(20, 20));
		Assert.Equal(0, widget.TextCount);

		var unfocused = Snapshots.At(20, 20);
		unfocused.TextCharacters.Add('x');
		canvas.ProcessInput(unfocused);
		Assert.Equal(0, widget.TextCount, "text is not delivered to an unfocused widget");

		canvas.ProcessInput(Snapshots.LeftDown(20, 20));
		canvas.ProcessInput(Snapshots.LeftUp(20, 20));
		Assert.Same(widget, canvas.Focused);

		var typed = Snapshots.At(20, 20);
		typed.TextCharacters.Add('x');
		typed.TextCharacters.Add('y');
		canvas.ProcessInput(typed);

		Assert.Equal(2, widget.TextCount);
		Assert.Equal('y', widget.LastCharacter);

		canvas.Dispose();
	}

	private static void NoTargetIsSafe()
	{
		var (canvas, _) = CanvasWithWidget();

		canvas.ProcessInput(Snapshots.At(120, 120));
		canvas.ProcessInput(Snapshots.LeftDown(120, 120));
		canvas.ProcessInput(Snapshots.LeftUp(120, 120));

		Assert.Null(canvas.Focused, "clicking empty canvas does not create focus");

		canvas.Dispose();
	}
}
