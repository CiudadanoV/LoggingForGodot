namespace LoggingForGodot;

using System;

/// <summary>
/// A simple logging interface to abstract away the logging implementation. 
/// </summary>
public interface ILogging
{
  void LogTrace(string message);
  void LogDebug(string message);
  void LogInformation(string message);
  void LogWarning(string message);
  void LogError(string message);
  void LogError(Exception ex, string message);
  void LogFatal(string message);
  void LogFatal(Exception ex, string message);

}

