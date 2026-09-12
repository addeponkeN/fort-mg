namespace Fort.MG.Gui.Tests;

/// <summary>Thrown by <see cref="Assert"/> when an expectation is not met.</summary>
internal sealed class AssertionException : Exception
{
	public AssertionException(string message)
		: base(message)
	{
	}
}
