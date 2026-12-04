using System.Globalization;

namespace Fort.MG.Gui.Tests;

/// <summary>
/// Minimal, dependency-free assertions. Every failure throws
/// <see cref="AssertionException"/> so the runner can report it as one failed test.
/// </summary>
internal static class Assert
{
	public static void True(bool condition, string? message = null)
	{
		if (!condition)
			throw new AssertionException(message ?? "Expected true but got false.");
	}

	public static void False(bool condition, string? message = null)
	{
		if (condition)
			throw new AssertionException(message ?? "Expected false but got true.");
	}

	public static void Equal<T>(T expected, T actual, string? message = null)
	{
		if (!EqualityComparer<T>.Default.Equals(expected, actual))
			throw new AssertionException(message ?? $"Expected {Format(expected)} but got {Format(actual)}.");
	}

	public static void NotEqual<T>(T expected, T actual, string? message = null)
	{
		if (EqualityComparer<T>.Default.Equals(expected, actual))
			throw new AssertionException(message ?? $"Expected a value other than {Format(expected)}.");
	}

	public static void Same(object? expected, object? actual, string? message = null)
	{
		if (!ReferenceEquals(expected, actual))
			throw new AssertionException(message ?? $"Expected the same instance as {Format(expected)}.");
	}

	public static void NotSame(object? expected, object? actual, string? message = null)
	{
		if (ReferenceEquals(expected, actual))
			throw new AssertionException(message ?? $"Expected a different instance than {Format(expected)}.");
	}

	public static void Null(object? value, string? message = null)
	{
		if (value != null)
			throw new AssertionException(message ?? $"Expected null but got {Format(value)}.");
	}

	public static void NotNull(object? value, string? message = null)
	{
		if (value == null)
			throw new AssertionException(message ?? "Expected a non-null value.");
	}

	public static void InRange(float expected, float actual, float tolerance, string? message = null)
	{
		if (MathF.Abs(expected - actual) > tolerance)
			throw new AssertionException(message ?? $"Expected {Format(expected)} ± {Format(tolerance)} but got {Format(actual)}.");
	}

	public static void Throws<TException>(Action action, string? message = null)
		where TException : Exception
	{
		try
		{
			action();
		}
		catch (TException)
		{
			return;
		}
		catch (Exception other)
		{
			throw new AssertionException(message ?? $"Expected {typeof(TException).Name} but got {other.GetType().Name}: {other.Message}");
		}

		throw new AssertionException(message ?? $"Expected {typeof(TException).Name} but nothing was thrown.");
	}

	public static void SequenceEqual<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual, string? message = null)
	{
		if (expected.Count != actual.Count)
			throw new AssertionException(message ?? $"Expected {expected.Count} item(s) [{Join(expected)}] but got {actual.Count} [{Join(actual)}].");

		for (int i = 0; i < expected.Count; i++)
		{
			if (!EqualityComparer<T>.Default.Equals(expected[i], actual[i]))
				throw new AssertionException(message ?? $"Item {i}: expected {Format(expected[i])} but got {Format(actual[i])}.");
		}
	}

	private static string Join<T>(IReadOnlyList<T> items) => string.Join(", ", items.Select(item => Format(item)));

	private static string Format(object? value) => value switch
	{
		null => "null",
		string s => $"\"{s}\"",
		IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
		_ => value.ToString() ?? "?",
	};
}
