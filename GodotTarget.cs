namespace LoggingForGodot;

using Godot;
using NLog;
using NLog.Targets;

[Target("Godot")]
public sealed class GodotTarget : TargetWithLayout
{
  public GodotTarget()
  {
    Name = "Godot";
  }

  protected override void Write(LogEventInfo logEvent)
  {
    string message = Layout.Render(logEvent);

    if (logEvent.Level >= LogLevel.Error)
    {
      GD.PrintErr(message);
    }
    else if (logEvent.Level >= LogLevel.Warn)
    {
      GD.PushWarning(message);
    }
    else
    {
      GD.Print(message);
    }
  }
}