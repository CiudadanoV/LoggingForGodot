namespace LoggingForGodot;

using NLog;
using System;

/// <summary>
/// Provides logging functionality for applications, supporting various log levels such as Trace, Debug, Information,
/// Warning, Error, and Fatal.
/// </summary>
/// <remarks>This service acts as a wrapper around a logging implementation, enabling structured and consistent
/// logging throughout the application. It supports logging messages and exceptions at different severity
/// levels.</remarks>
public class LoggerService : ILogging
{
  private readonly Logger _logger;

  public LoggerService(Logger logger)
  {
    _logger = logger ?? throw new ArgumentNullException(nameof(logger));
  }

  public LoggerService(string loggerName)
  {
    _logger = LogManager.GetLogger(loggerName);
  }

  public void LogTrace(string message)
  {
    _logger.Trace(message);
  }

  public void LogDebug(string message)
  {
    _logger.Debug(message);
  }

  public void LogInformation(string message)
  {
    _logger.Info(message);
  }

  public void LogWarning(string message)
  {
    _logger.Warn(message);
  }

  public void LogError(string message)
  {
    _logger.Error(message);
  }

  public void LogError(Exception ex, string message)
  {
    _logger.Error(ex, message);
  }

  public void LogFatal(string message)
  {
    _logger.Fatal(message);
  }
  public void LogFatal(Exception ex, string message)
  {
    _logger.Fatal(ex, message);
  }
}