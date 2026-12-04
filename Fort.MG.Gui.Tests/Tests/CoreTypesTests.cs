using Microsoft.Xna.Framework;

namespace Fort.MG.Gui.Tests;

/// <summary>Value/layout primitives the whole widget tree builds on.</summary>
internal static class CoreTypesTests
{
	public static void Register()
	{
		TestRunner.Add("RectF: edges, center and containment", RectFEdgesAndContainment);
		TestRunner.Add("RectF: containment is half-open (right/bottom exclusive)", RectFHalfOpenContainment);
		TestRunner.Add("RectF: ToRectangle floors the origin, ceils the extent and clamps negative sizes", RectFToRectangle);
		TestRunner.Add("RectF: Inflate grows the rect in place", RectFInflate);
		TestRunner.Add("RectF: equality operators compare all four fields", RectFEquality);
		TestRunner.Add("Thickness: constructors expand as documented", ThicknessConstructors);
		TestRunner.Add("Thickness: implicit conversion from a uniform float", ThicknessImplicitConversion);
	}

	private static void RectFEdgesAndContainment()
	{
		var rect = new RectF(10, 20, 100, 50);

		Assert.Equal(10f, rect.Left);
		Assert.Equal(20f, rect.Top);
		Assert.Equal(110f, rect.Right);
		Assert.Equal(70f, rect.Bottom);
		Assert.Equal(new Vector2(10, 20), rect.Position);
		Assert.Equal(new Vector2(100, 50), rect.Size);
		Assert.Equal(new Vector2(60, 45), rect.Center);

		var fromVectors = new RectF(new Vector2(10, 20), new Vector2(100, 50));
		Assert.Equal(rect, fromVectors);
	}

	private static void RectFHalfOpenContainment()
	{
		var rect = new RectF(10, 20, 100, 50);

		Assert.True(rect.Contains(new Vector2(10, 20)), "top-left corner must be inside");
		Assert.True(rect.Contains(new Vector2(109.99f, 69.99f)), "just inside bottom-right must be inside");
		Assert.False(rect.Contains(new Vector2(110, 70)), "right/bottom edges are exclusive");
		Assert.False(rect.Contains(new Vector2(9.99f, 20)), "just left of the rect is outside");
		Assert.False(rect.Contains(new Vector2(10, 19.99f)), "just above the rect is outside");
	}

	private static void RectFToRectangle()
	{
		// The origin is floored and the far edge is ceiled, so a fractional rect always covers every
		// pixel it touches — slices drawn side by side cannot leave a 1px seam between them.
		var fractional = new RectF(1.9f, 2.1f, 3.2f, 4.9f).ToRectangle();
		Assert.Equal(new Rectangle(1, 2, 5, 5), fractional);

		var integral = new RectF(1, 2, 3, 4).ToRectangle();
		Assert.Equal(new Rectangle(1, 2, 3, 4), integral);

		// An inverted rect collapses to zero rather than carrying negative extents.
		var negative = new RectF(5, 5, -10, -10).ToRectangle();
		Assert.Equal(new Rectangle(5, 5, 0, 0), negative);
	}

	private static void RectFInflate()
	{
		var rect = new RectF(0, 0, 10, 10);
		rect.Inflate(2, 3);

		Assert.Equal(-2f, rect.X);
		Assert.Equal(-3f, rect.Y);
		Assert.Equal(14f, rect.Width);
		Assert.Equal(16f, rect.Height);
	}

	private static void RectFEquality()
	{
		var a = new RectF(1, 2, 3, 4);

		Assert.True(a == new RectF(1, 2, 3, 4));
		Assert.True(a != new RectF(1, 2, 3, 5));
		Assert.True(a.Equals((object)new RectF(1, 2, 3, 4)));
		Assert.Equal(a.GetHashCode(), new RectF(1, 2, 3, 4).GetHashCode());
		Assert.Equal("(1, 2, 3, 4)", a.ToString());
	}

	private static void ThicknessConstructors()
	{
		var uniform = new Thickness(4);
		Assert.Equal(4f, uniform.Left);
		Assert.Equal(4f, uniform.Top);
		Assert.Equal(4f, uniform.Right);
		Assert.Equal(4f, uniform.Bottom);

		var symmetric = new Thickness(2, 6);
		Assert.Equal(2f, symmetric.Left);
		Assert.Equal(2f, symmetric.Right);
		Assert.Equal(6f, symmetric.Top);
		Assert.Equal(6f, symmetric.Bottom);

		var explicitSides = new Thickness(1, 2, 3, 4);
		Assert.Equal(1f, explicitSides.Left);
		Assert.Equal(2f, explicitSides.Top);
		Assert.Equal(3f, explicitSides.Right);
		Assert.Equal(4f, explicitSides.Bottom);
		Assert.Equal(4f, explicitSides.Horizontal);
		Assert.Equal(6f, explicitSides.Vertical);
	}

	private static void ThicknessImplicitConversion()
	{
		Thickness thickness = 7f;

		Assert.Equal(7f, thickness.Left);
		Assert.Equal(7f, thickness.Bottom);
	}
}
