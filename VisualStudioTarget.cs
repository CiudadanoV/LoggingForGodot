namespace LoggingForGodot;

using NLog;
using NLog.Layouts;
using NLog.Targets;
using System.Diagnostics;

/// <summary>
/// Personalized target to send messages to the debugger window.
/// </summary>
[Target("VisualStudioTarget")]
public class VisualStudioTarget : TargetWithLayout
{
  public VisualStudioTarget()
  {
    Name = "debugger";
  }

  public VisualStudioTarget(string name)
  {
    Name = name;
  }

  protected override void Write(LogEventInfo logEvent)
  {
    string logMessage = Layout.Render(logEvent);
    if (!string.IsNullOrEmpty(logMessage))
    {
      // Use Debugger.Log instead of Debug.Write
      Debugger.Log(0, null, logMessage);
    }
  }
}