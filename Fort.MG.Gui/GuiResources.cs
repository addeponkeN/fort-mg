using FontStashSharp;

namespace Fort.MG.Gui;

/// <summary>
/// Owns GUI font systems and the default font. Loads lazily from the MonoGame
/// content root's "fonts" folder (same convention the old implementation used).
/// </summary>
public sealed class GuiResources : IDisposable
{
	private FontSystem? _defaultFontSystem;
	private readonly Dictionary<string, FontSystem> _fonts = new();
	private string _contentRoot = string.Empty;

	public bool HasDefaultFont => _defaultFontSystem != null;

	public DynamicSpriteFont? GetDefaultFont(float size = 16f) => EnsureDefaultFont()?.GetFont(size);

	public DynamicSpriteFont? GetFont(string name, float size = 16f) =>
		_fonts.TryGetValue(name, out var system) ? system.GetFont(size) : null;

	public IReadOnlyCollection<string> FontNames => _fonts.Keys;

	public FontSystem? LoadFont(string relativePath)
	{
		EnsureContentRoot();

		// Accept either a bare file name or a path relative to the fonts folder.
		var fullPath = relativePath.StartsWith(_contentRoot, StringComparison.OrdinalIgnoreCase)
			? relativePath
			: Path.Combine(_contentRoot, relativePath);

		if (!File.Exists(fullPath))
			return null;

		var name = Path.GetFileNameWithoutExtension(fullPath);
		if (_fonts.TryGetValue(name, out var existing))
			return existing;

		var system = new FontSystem(new FontSystemSettings
		{
			FontResolutionFactor = 2f,
		});
		system.AddFont(File.ReadAllBytes(fullPath));
		_fonts.Add(name, system);
		return system;
	}

	private FontSystem? EnsureDefaultFont()
	{
		if (_defaultFontSystem != null)
			return _defaultFontSystem;

		EnsureContentRoot();
		_defaultFontSystem = LoadFont("defaultfont.ttf");
		return _defaultFontSystem;
	}

	private void EnsureContentRoot()
	{
		if (_contentRoot.Length > 0)
			return;

		var contentRoot = FortCore.Game?.Content?.RootDirectory;
		_contentRoot = Path.Combine(
			Directory.GetCurrentDirectory(),
			contentRoot ?? "Content",
			"fonts");
	}

	public void Dispose()
	{
		_defaultFontSystem?.Dispose();
		_defaultFontSystem = null;

		foreach (var system in _fonts.Values)
			system.Dispose();
		_fonts.Clear();
	}
}
