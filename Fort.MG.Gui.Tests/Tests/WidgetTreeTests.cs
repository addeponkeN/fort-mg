using Microsoft.Xna.Framework;

namespace Fort.MG.Gui.Tests;

/// <summary>
/// The widget tree contract: one parent per widget, parent links kept in sync,
/// measure/arrange producing the documented bounds.
/// </summary>
internal static class WidgetTreeTests
{
	public static void Register()
	{
		TestRunner.Add("WidgetCollection: Add sets the parent link and notifies the child", CollectionAdd);
		TestRunner.Add("WidgetCollection: adding a parented widget reparents it", CollectionReparents);
		TestRunner.Add("WidgetCollection: Remove/RemoveAt/Clear unparent and notify", CollectionRemoveVariants);
		TestRunner.Add("WidgetCollection: Insert places a child at an index", CollectionInsert);
		TestRunner.Add("WidgetCollection: the indexer setter is rejected", CollectionIndexerSetThrows);
		TestRunner.Add("WidgetCollection: Children is created lazily and reused", ChildrenIsLazilyCreated);
		TestRunner.Add("Widget: adding a child invalidates measure", AddInvalidatesMeasure);
		TestRunner.Add("Widget: explicit Size overrides MeasureOverride", ExplicitSizeWins);
		TestRunner.Add("Panel: measure is the max child size plus padding", PanelMeasureIncludesPadding);
		TestRunner.Add("Panel: invisible children are excluded from measure", InvisibleChildExcludedFromMeasure);
		TestRunner.Add("Panel: arrange places children inside the padded content area", PanelArrangeUsesContentBounds);
		TestRunner.Add("Panel: an explicit Position overrides the content origin", PanelArrangeHonoursPosition);
		TestRunner.Add("Panel: FindDescendant walks the tree depth-first", FindDescendant);
	}

	private static void CollectionAdd()
	{
		var parent = new TestWidget();
		var child = new TestWidget();

		parent.Children.Add(child);

		Assert.Equal(1, parent.Children.Count);
		Assert.Same(parent, child.Parent);
		Assert.Same(parent, parent.Children[0]);
		Assert.True(parent.Children.Contains(child));
		Assert.Equal(0, parent.Children.IndexOf(child));
		Assert.Equal(1, child.AddedToTreeCount);
		Assert.False(parent.Children.IsReadOnly);
	}

	private static void CollectionReparents()
	{
		var first = new TestWidget();
		var second = new TestWidget();
		var child = new TestWidget();

		first.Children.Add(child);
		second.Children.Add(child);

		Assert.Equal(0, first.Children.Count);
		Assert.Equal(1, second.Children.Count);
		Assert.Same(second, child.Parent);
		Assert.Equal(1, child.RemovedFromTreeCount);
		Assert.Equal(2, child.AddedToTreeCount, "the child was attached to both parents in turn");
	}

	private static void CollectionRemoveVariants()
	{
		var parent = new TestWidget();
		var a = new TestWidget();
		var b = new TestWidget();
		var c = new TestWidget();
		parent.Children.Add(a);
		parent.Children.Add(b);
		parent.Children.Add(c);

		Assert.True(parent.Children.Remove(b));
		Assert.Null(b.Parent);
		Assert.Equal(1, b.RemovedFromTreeCount);
		Assert.False(parent.Children.Remove(new TestWidget()), "removing an unrelated widget reports false");

		parent.Children.RemoveAt(0);
		Assert.Null(a.Parent);

		parent.Children.Clear();
		Assert.Equal(0, parent.Children.Count);
		Assert.Null(c.Parent);
		Assert.Equal(1, c.RemovedFromTreeCount);

		parent.Children.Clear(); // idempotent
		Assert.Equal(0, parent.Children.Count);
	}

	private static void CollectionInsert()
	{
		var parent = new TestWidget();
		var a = new TestWidget();
		var b = new TestWidget();
		var inserted = new TestWidget();

		parent.Children.Add(a);
		parent.Children.Add(b);
		parent.Children.Insert(1, inserted);

		Assert.Equal(3, parent.Children.Count);
		Assert.Same(a, parent.Children[0]);
		Assert.Same(inserted, parent.Children[1]);
		Assert.Same(b, parent.Children[2]);
		Assert.Same(parent, inserted.Parent);
	}

	private static void CollectionIndexerSetThrows()
	{
		var parent = new TestWidget();
		parent.Children.Add(new TestWidget());

		Assert.Throws<NotSupportedException>(() => parent.Children[0] = new TestWidget());
	}

	private static void ChildrenIsLazilyCreated()
	{
		var widget = new TestWidget();

		Assert.Same(widget.Children, widget.Children);
		Assert.Equal(0, widget.Children.Count);
	}

	private static void AddInvalidatesMeasure()
	{
		var panel = new Panel();
		var first = panel.Measure(new Vector2(1000, 1000));
		Assert.Equal(Vector2.Zero, first);

		panel.Children.Add(new TestWidget { Measured = new Vector2(30, 40) });

		Assert.Equal(new Vector2(30, 40), panel.Measure(new Vector2(1000, 1000)));
	}

	private static void ExplicitSizeWins()
	{
		var widget = new TestWidget
		{
			Measured = new Vector2(10, 10),
			Size = new Vector2(80, 60),
		};

		Assert.Equal(new Vector2(80, 60), widget.Measure(new Vector2(1000, 1000)));
		Assert.Equal(new Vector2(80, 60), widget.DesiredSize);
	}

	private static void PanelMeasureIncludesPadding()
	{
		var panel = new Panel { Padding = new Thickness(5) };
		panel.Children.Add(new TestWidget { Measured = new Vector2(20, 10) });
		panel.Children.Add(new TestWidget { Measured = new Vector2(30, 40) });

		Assert.Equal(new Vector2(40, 50), panel.Measure(new Vector2(500, 500)));
	}

	private static void InvisibleChildExcludedFromMeasure()
	{
		var panel = new Panel();
		var hidden = new TestWidget { Measured = new Vector2(100, 100) };
		panel.Children.Add(hidden);
		hidden.IsVisible = false;

		Assert.Equal(Vector2.Zero, panel.Measure(new Vector2(500, 500)));
	}

	private static void PanelArrangeUsesContentBounds()
	{
		var panel = new Panel { Padding = new Thickness(5) };
		var child = new TestWidget { Measured = new Vector2(20, 10) };
		panel.Children.Add(child);

		panel.Measure(new Vector2(500, 500));
		panel.Arrange(new RectF(0, 0, 200, 100));

		Assert.Equal(new RectF(0, 0, 200, 100), panel.Bounds);
		Assert.Equal(new RectF(5, 5, 200 - 10, 100 - 10), panel.ContentBounds);
		Assert.Equal(new RectF(5, 5, 20, 10), child.Bounds);
	}

	private static void PanelArrangeHonoursPosition()
	{
		var panel = new Panel { Padding = new Thickness(5) };
		var child = new TestWidget
		{
			Measured = new Vector2(30, 40),
			Position = new Vector2(7, 9),
		};
		panel.Children.Add(child);

		panel.Measure(new Vector2(500, 500));
		panel.Arrange(new RectF(0, 0, 200, 100));

		Assert.Equal(new RectF(7, 9, 30, 40), child.Bounds);
	}

	private static void FindDescendant()
	{
		var root = new Panel();
		var branch = new Panel { Name = "branch" };
		var leaf = new TestWidget { Name = "leaf" };
		var other = new TestWidget { Name = "other" };
		root.Children.Add(other);
		root.Children.Add(branch);
		branch.Children.Add(leaf);

		// Depth-first: the nested leaf is reachable by name.
		Assert.Same(leaf, root.FindDescendant<TestWidget>("leaf"));
		Assert.Same(branch, root.FindDescendant<Panel>("branch"));
		Assert.Same(other, root.FindDescendant<TestWidget>("other"));

		// Unnamed lookup returns the first match of that type, in tree order.
		Assert.Same(other, root.FindDescendant<TestWidget>());
		Assert.Same(branch, root.FindDescendant<Panel>());

		// No match -> null, not a crash.
		Assert.Null(root.FindDescendant<TestWidget>("missing"));
	}
}
