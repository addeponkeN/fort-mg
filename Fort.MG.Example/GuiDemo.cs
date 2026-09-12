using Fort.MG.Gui;
using Fort.MG.Scenes;
using Microsoft.Xna.Framework;

namespace Fort.MG.Example;

/// <summary>
/// The GUI demo scene: one canvas exercising the whole new widget set (labels, buttons, checkbox,
/// slider, text box, dropdown, list box, scroll container, markdown, and draggable windows).
///
/// It owns nothing but the widget tree - Fort.MG.Engine's CanvasSystem calls Canvas.Update each
/// frame and Scene.Draw calls Canvas.Draw, so there is no per-frame wiring here. Floating windows go
/// on Canvas.Overlay so they draw above the tree and hit-test first; that also keeps the tree a
/// single child, which the canvas stretches to fill its virtual viewport.
///
/// Known gap (see PLAN.md): the widget surfaces here are flat/colour fills. The new
/// ThreeSlice/NineSlice backgrounds take a whole Texture2D and cannot slice a sub-region of an
/// atlas, so the old atlas-sliced skins are not reproduced.
/// </summary>
public sealed class GuiDemo : Scene
{
	private int _clicks;
	private int _windows;

	public override void Start()
	{
		base.Start();
		Build();
	}

	private void Build()
	{
		var root = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Spacing = 24,
			Padding = new Thickness(16),
		};

		var left = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
		var right = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
		root.Children.Add(left);
		root.Children.Add(right);

		// --- left column -----------------------------------------------------
		left.Children.Add(new Label { Text = "Fort.MG.Gui demo", FontSize = 22f, Size = new Vector2(440f, 30f) });

		var clickLabel = new Label { Text = "clicks: 0", Size = new Vector2(120f, 20f) };
		var play = new Button { Text = "Play", Size = new Vector2(110f, 26f) };
		play.Clicked += () =>
		{
			_clicks++;
			clickLabel.Text = $"clicks: {_clicks}";
		};
		left.Children.Add(Row(play, clickLabel));

		var checkLabel = new Label { Text = "checked: false", Size = new Vector2(140f, 20f) };
		var check = new Checkbox { Text = "Enable feature", Size = new Vector2(170f, 20f) };
		check.CheckedChanged += v => checkLabel.Text = $"checked: {v}";
		left.Children.Add(Row(check, checkLabel));

		var sliderValue = new Label { Text = "value: 5.00", Size = new Vector2(100f, 20f) };
		var slider = new Slider { Minimum = 0f, Maximum = 10f, Value = 5f, Size = new Vector2(200f, 24f) };
		slider.ValueChanged += v => sliderValue.Text = $"value: {v:0.00}";
		left.Children.Add(Row(slider, sliderValue));

		left.Children.Add(new TextBox { Placeholder = "type here...", Size = new Vector2(280f, 22f) });

		var dropdownStatus = new Label { Text = "dropdown: (none)", Size = new Vector2(150f, 20f) };
		var dropdown = new Dropdown { Size = new Vector2(170f, 24f) };
		dropdown.SetItems(["Alpha", "Beta", "Gamma", "Delta", "Epsilon", "Zeta", "Eta", "Theta", "Iota"]);
		dropdown.SelectionChanged += name => dropdownStatus.Text = $"dropdown: {name ?? "(none)"}";
		left.Children.Add(Row(dropdown, dropdownStatus));

		left.Children.Add(new MarkdownLabel
		{
			Text = "<green>ready</green> <yellow>warning</yellow> <red>failed</red> plain",
			Size = new Vector2(400f, 24f),
		});

		// --- right column ----------------------------------------------------
		var tall = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2 };
		for (var i = 0; i < 30; i++)
			tall.Children.Add(new Label { Text = $"scrolled row {i}", Size = new Vector2(180f, 18f) });
		right.Children.Add(new ScrollContainer { Size = new Vector2(220f, 130f), Content = tall });

		var listStatus = new Label { Text = "list: (none)", Size = new Vector2(220f, 20f) };
		var list = new ListBox { Size = new Vector2(220f, 130f), ItemSpacing = 2 };
		for (var i = 0; i < 12; i++)
			list.AddItem(new Label { Text = $"item {i}", Size = new Vector2(200f, 18f) });
		list.SelectionChanged += index => listStatus.Text = $"list: item {index}";
		right.Children.Add(list);
		right.Children.Add(listStatus);

		var windowCount = new Label { Text = "windows: 0", Size = new Vector2(120f, 20f) };
		var addWindow = new Button { Text = "Add window", Size = new Vector2(120f, 26f) };
		addWindow.Clicked += () => AddWindow(++_windows, windowCount);
		right.Children.Add(Row(addWindow, windowCount));

		// A single child without an explicit size is stretched to the canvas.
		Canvas.Content = root;

		AddWindow(++_windows, windowCount);
	}

	private static StackPanel Row(params Widget[] children)
	{
		var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
		for (var i = 0; i < children.Length; i++)
			row.Children.Add(children[i]);
		return row;
	}

	private void AddWindow(int number, Label windowCount)
	{
		var window = new Window
		{
			Title = $"Window {number}",
			Position = new Vector2(620f + number * 20f, 140f + number * 22f),
			Size = new Vector2(260f, 140f),
		};

		var content = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
		content.Children.Add(new Label { Text = "drag my title bar", Size = new Vector2(200f, 18f) });
		var close = new Button { Text = "Close", Size = new Vector2(90f, 24f) };
		content.Children.Add(close);
		window.Children.Add(content);

		close.Clicked += () =>
		{
			Canvas.Overlay.Children.Remove(window);
			windowCount.Text = $"windows: {Canvas.Overlay.Children.Count}";
		};

		Canvas.Overlay.Children.Add(window);
		windowCount.Text = $"windows: {Canvas.Overlay.Children.Count}";
	}
}
