using Fort.MG.Gui;

namespace Fort.MG.Systems;

public class CanvasSystem : EngineSystem
{
	public Canvas Canvas { get; set; }

	public override void Init()
	{
		base.Init();
		Canvas = new Canvas(Screen.Width, Screen.Height);
	}

	public override void Update(IGameContext t)
	{
		base.Update(t);
		// Layout, input routing and widget updates all happen inside Canvas.Update; there is no
		// separate Render pass any more (Scene draws the canvas from Scene.Draw).
		Canvas.Update(FortEngine.Time);
	}

	public void DrawGui()
	{
		Canvas.Draw();
	}
}
