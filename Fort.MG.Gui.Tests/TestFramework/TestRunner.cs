using System.Diagnostics;

namespace Fort.MG.Gui.Tests;

/// <summary>
/// Explicitly-registered, dependency-free test runner. The process exit code is the
/// number of failed tests (0 == green).
/// </summary>
internal static class TestRunner
{
	private static readonly List<TestCase> Cases = new();
	private static readonly List<string> Failures = new();

	public static void Add(string name, Action body) => Cases.Add(new TestCase(name, body));

	public static int Run()
	{
		var stopwatch = Stopwatch.StartNew();

		foreach (var test in Cases)
		{
			try
			{
				test.Body();
				Console.WriteLine($"  PASS  {test.Name}");
			}
			catch (Exception ex)
			{
				Failures.Add($"{test.Name}: {ex.Message}");
				Console.WriteLine($"  FAIL  {test.Name}");
				Console.WriteLine($"        {ex.Message}");

				if (ex is not AssertionException && ex.StackTrace != null)
					Console.WriteLine(Indent(ex.StackTrace));
			}
		}

		stopwatch.Stop();

		int passed = Cases.Count - Failures.Count;
		Console.WriteLine();
		Console.WriteLine($"  {passed}/{Cases.Count} passed in {stopwatch.ElapsedMilliseconds} ms");

		if (Failures.Count > 0)
		{
			Console.WriteLine($"  {Failures.Count} failure(s):");
			foreach (var failure in Failures)
				Console.WriteLine($"    - {failure}");
		}

		return Failures.Count;
	}

	private static string Indent(string text) =>
		"        " + text.ReplaceLineEndings("\n        ");

	private sealed record TestCase(string Name, Action Body);
}
