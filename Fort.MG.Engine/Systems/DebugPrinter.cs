using System.Diagnostics;
using FontStashSharp;
using Fort.MG.EntitySystem;
using Fort.MG.Gui;
using Microsoft.Xna.Framework;

namespace Fort.MG.Systems;

public interface IDebugDrawable
{
    void DrawDebug();
}

public class DebugPrinter : EngineSystem, IFortDrawableGui
{
    private static Vector2 _position = new Vector2(4, 10);
    private static int _spacing = 14;
    private int _i;

    private int _fps;
    private float _ms;

    private Stopwatch _sw;

    // Created at Start (resources) / on first draw (renderer); the non-null seed documents that.
    private GuiResources _resources = null!;
    private GuiRenderer _renderer = null!;

    public DebugPrinter()
    {
        _sw = new Stopwatch();
    }

    public override void Start()
    {
        base.Start();
        _resources = new();
    }

    public override void Update(IGameContext t)
    {
        base.Update(t);
        _fps += (int)((1f / FortEngine.Time.ElapsedGameTime.TotalSeconds - _fps) * 0.1);
    }

    /// <summary>
    /// Drawn outside any ambient SpriteBatch (see FortEngine.Draw) through the Gui renderer, so it
    /// takes the same path the Canvas does. This used to run inside the camera-transformed gizmo
    /// batch; the overlay is screen-space now.
    /// </summary>
    public void DrawGui()
    {
        var font = _resources.GetDefaultFont();
        if (font == null)
            return;

        _i = 0;
        var cam = FortEngine.Cam;
        var mouse = Input.MousePos;
        var mouseWorld = Input.MouseTransformedPos(cam.UpdateMatrix);

        _renderer ??= new GuiRenderer(Graphics.SpriteBatch);
        _renderer.Begin(Matrix.Identity);

        Draw(font, $"fps: {_fps:N0}");
        Draw(font, $"ms: {_ms:N5}");
        Draw(font, $"swaps: {Graphics.GraphicsDevice.Metrics.TextureCount}");
        Draw(font, "");
        Draw(font, $"mouse: {mouse.X}, {mouse.Y}");
        Draw(font, $"mouse world: {mouseWorld.X}, {mouseWorld.Y}");
        Draw(font, $"cam: {cam.Bounds}");

        _renderer.End();
    }

    private void Draw(SpriteFontBase font, string text)
    {
        _renderer.DrawText(font, text, new Vector2(_position.X, _position.Y + _i++ * _spacing), Color.White);
    }

    public void OnDrawBegin()
    {
        _sw.Restart();
    }

    public void OnDrawEnd()
    {
        _sw.Stop();
        _ms = (float)_sw.Elapsed.TotalMilliseconds;
    }
}