using Fort.MG.Gui.Tests;

// Headless test entry point for Fort.MG.Gui. Exit code == number of failed tests.
// No GraphicsDevice / Game instance is ever created here: canvas interaction is driven
// through Canvas.PerformLayout() / Canvas.ProcessInput(snapshot).
CoreTypesTests.Register();
WidgetTreeTests.Register();
FocusTests.Register();
InputRoutingTests.Register();

Console.WriteLine("Fort.MG.Gui headless tests");
Console.WriteLine();

return TestRunner.Run();
