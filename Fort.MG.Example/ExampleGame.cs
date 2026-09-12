using System.Diagnostics;
using FontStashSharp;
using Fort.MG.Editor;
using Fort.MG.Gui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Fort.MG.Example;

public class ExampleGame : FortGame
{
	private EntityEditorSystem? _editor;

	private readonly GuiResources _resources = new();
	private GuiRenderer? _renderer;

	protected override void Initialize()
	{
		base.Initialize();
		Screen.VSync = false;
		LimitFPS(300);
	}

	protected override void LoadContent()
	{
		base.LoadContent();

		FortEngine.RegisterSystem<EntityEditorSystem>();
		_editor = FortEngine.GetSystem<EntityEditorSystem>();

		// The demo UI lives in its own scene (see GuiDemo): Scene.Draw draws that scene's canvas,
		// and the editor's canvas is drawn on top from Draw below.
		SceneManager.SetScene(new GuiDemo());
	}

	protected override void Update(GameTime gt)
	{
		base.Update(gt);
		if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed ||
		    Keyboard.GetState().IsKeyDown(Keys.Escape))
			Exit();
	}

	protected override void UpdateGame(GameTime gt)
	{
		base.UpdateGame(gt);

		// Rebuild the demo scene on demand.
		if (Input.KeyClick(Keys.F5))
			SceneManager.SetScene(new GuiDemo());
	}

	protected override void Draw(GameTime gt)
	{
		swDrawMs.Restart();
		base.Draw(gt);

		// No ambient batch is open here: the scene's canvas and the editor's canvas each own their
		// own SpriteBatch.Begin/End (through their GuiRenderer).
		_editor?.DrawGui();
		swDrawMs.Stop();

		DrawDebug(gt);
	}

	public void DrawDebug(GameTime gt)
	{
		var met = GraphicsDevice.Metrics;
		i = 0;

		elapsedTime += (float)gt.ElapsedGameTime.TotalSeconds;
		frameCount++;

		if (elapsedTime >= 1.0f) // Every second, update FPS
		{
			fps = frameCount / elapsedTime;
			frameCount = 0;
			elapsedTime = 0;
		}

		var font = _resources.GetDefaultFont();
		if (font == null)
			return;

		_renderer ??= new GuiRenderer(Graphics.SpriteBatch);
		_renderer.Begin(Matrix.Identity);

		DrawText(font, $"FPS: {fps:N2}");
		DrawText(font, $"Draw MS: {swDrawMs.Elapsed.TotalMilliseconds}ms");
		DrawText(font, $"Draw Calls: {met.DrawCount}");
		DrawText(font, $"Texture Swaps: {met.TextureCount}");
		DrawText(font, $"Sprite & Text Calls: {met.SpriteCount}");

		_renderer.End();
	}

	private float fps;
	private float elapsedTime;
	private int frameCount;
	private int i;
	private readonly Stopwatch swDrawMs = new();

	private void DrawText(SpriteFontBase font, string text)
	{
		_renderer!.DrawText(font, text, new Vector2(4, 300 + i++ * 16), Color.White);
	}
}
