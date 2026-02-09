namespace LoggingForGodot;

using NLog;
using NLog.Config;
using NLog.Targets;
using System.Collections.Generic;

public static class LoggerFactory
{
  // Used for saving the state of the log levels for each target.
  private static readonly Dictionary<string, List<LogLevel>> _enabledLevelsByTarget
      = new Dictionary<string, List<LogLevel>>();

  // Save the current state of the log levels for each target
  private static readonly Dictionary<string, List<LogLevel>> _currentEnabledLevelsByTarget
      = new Dictionary<string, List<LogLevel>>();

  // Collection to track created loggers
  private static readonly HashSet<string> _createdLoggers = new HashSet<string>();

  private static readonly object _lockObject = new object();
  private static string? _activeLoggerFilter = null;

  static LoggerFactory()
  {
    // Configure NLog if it hasn't been configured already via an external file.
    if (LogManager.Configuration == null)
    {
      ConfigureNLog();
    }

    // Save the initial state log levels by target.
    SaveInitialLogLevels();
    SaveCurrentLogLevels();
  }

  /// <summary>
  /// Cleans up old log folders that are older than the specified number of days.
  /// </summary>
  /// <param name="daysToKeep">Number of days to retain log folders. Folders older than this will be deleted.</param>
  /// <param name="logsBasePath">Base path where daily log folders are stored. If null, uses "${basedir}/logs".</param>
  /// <remarks>
  /// This method should be called during application startup to prevent accumulation of old log folders.
  /// Since NLog does not automatically delete entire folders, this provides manual cleanup functionality.
  /// </remarks>
  public static void CleanupOldLogFolders(int daysToKeep, string? logsBasePath = null)
  {
    try
    {
      var basePath = logsBasePath ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
      
      if (!Directory.Exists(basePath))
        return;

      var cutoffDate = DateTime.Now.Date.AddDays(-daysToKeep);
      var directories = Directory.GetDirectories(basePath);

      foreach (var dir in directories)
      {
        var folderName = Path.GetFileName(dir);

        // Try to parse folder name as yyyy-MM-dd. If it doesn't match this format, skip it.
        if (DateTime.TryParseExact(folderName, "yyyy-MM-dd", 
            System.Globalization.CultureInfo.InvariantCulture, 
            System.Globalization.DateTimeStyles.None, 
            out DateTime folderDate))
        {
          if (folderDate < cutoffDate)
          {
            try
            {
              Directory.Delete(dir, true);
            }
            catch (Exception ex)
            {
              // Log error but continue with other folders.
              var logger = LogManager.GetLogger("LoggerFactory");
              logger.Warn($"Failed to delete old log folder '{dir}': {ex.Message}");
            }
          }
        }
      }
    }
    catch (Exception ex)
    {
      var logger = LogManager.GetLogger("LoggerFactory");
      logger.Error(ex, "Error during log folder cleanup");
    }
  }

  public static ILogging CreateLogger<T>()
  {
    var loggerName = typeof(T).FullName ?? typeof(T).Name;

    lock (_lockObject)
    {
       // Register the loggers
      _createdLoggers.Add(loggerName);
    }

    return new LoggerService(LogManager.GetLogger(loggerName));
  }

  public static ILogging CreateLogger(string categoryName)
  {
    lock (_lockObject)
    {
      // Register the loggers
      _createdLoggers.Add(categoryName);
    }

    return new LoggerService(LogManager.GetLogger(categoryName));
  }

  /// <summary>
  /// Gets a read-only collection of all logger names that have been created during the application lifetime.
  /// </summary>
  /// <returns>A read-only collection containing the names of all loggers that have been instantiated.</returns>
  /// <remarks>
  /// The collection includes loggers created via both <see cref="CreateLogger{T}"/> and <see cref="CreateLogger(string)"/> methods.
  /// </remarks>
  public static IReadOnlyCollection<string> GetCreatedLoggers()
  {
    lock (_lockObject)
    {
      return _createdLoggers.ToList().AsReadOnly();
    }
  }

  /// <summary>
  /// Function to check if the NLog configuration is initialized.
  /// </summary>
  /// <returns>Returns the current NLog configuration</returns>
  /// <exception cref="InvalidOperationException"></exception>
  private static LoggingConfiguration CheckConfiguration()
  {
    var config = LogManager.Configuration ?? throw new InvalidOperationException("NLog configuration is not initialized.");
    return config;
  }

  /// <summary>
  /// Function to save the initial log levels for each target.
  /// </summary>
  private static void SaveInitialLogLevels()
  {
    var config = CheckConfiguration();
    foreach (var rule in config.LoggingRules)
    {
      foreach (var target in rule.Targets)
      {
        var levels = new List<LogLevel>();

        for (int i = 0; i <= 5; i++) // LogLevel.Trace to LogLevel.Fatal. 6 levels.
        {
          var logLevel = LogLevel.FromOrdinal(i);
          if (rule.IsLoggingEnabledForLevel(logLevel))
          {
            levels.Add(logLevel);
          }
        }

        _enabledLevelsByTarget[target.Name] = levels;
      }
    }
  }

  /// <summary>
  /// Saves the current logging levels enabled for each logging target.
  /// </summary>
  /// <remarks>This method clears the existing log level mappings and rebuilds them by iterating through the
  /// logging rules and their associated targets in the current logging configuration. The enabled log levels for each
  /// target are determined and stored for future reference.</remarks>
  private static void SaveCurrentLogLevels()
  {
    //TODO: Very similar to SaveInitialLogLevels. Refactor to avoid code duplication.
    var config = CheckConfiguration();
    _currentEnabledLevelsByTarget.Clear();
    foreach (var rule in config.LoggingRules)
    {
      foreach (var target in rule.Targets)
      {
        var levels = new List<LogLevel>();
        for (int i = 0; i <= 5; i++) // LogLevel.Trace to LogLevel.Fatal. 6 levels.
        {
          var logLevel = LogLevel.FromOrdinal(i);
          if (rule.IsLoggingEnabledForLevel(logLevel))
          {
            levels.Add(logLevel);
          }
        }
        _currentEnabledLevelsByTarget[target.Name] = levels;
      }
    }
  }

  /// <summary>
  /// Restores the logging configuration to the initial values saved at application startup.
  /// </summary>
  public static void RestoreDefaultLogging()
  {
    var config = CheckConfiguration();

    // First we deactivate all levels for all rules to avoid conflicts.
    foreach (var rule in config.LoggingRules)
    {
      rule.DisableLoggingForLevels(LogLevel.Trace, LogLevel.Fatal);
    }

    // We restore the specific levels per target as initially saved.
    foreach (var rule in config.LoggingRules)
    {
      foreach (var target in rule.Targets)
      {
        if (_enabledLevelsByTarget.ContainsKey(target.Name))
        {
          // Restore levels for this target
          foreach (var level in _enabledLevelsByTarget[target.Name])
          {
            rule.EnableLoggingForLevel(level);
          }
        }
      }
    }

    // Apply the changes.
    LogManager.ReconfigExistingLoggers();
  }


  /// <summary>
  /// Function that configures NLog programmatically.
  /// </summary>
  private static void ConfigureNLog()
  {
    var config = new LoggingConfiguration();

    // Target for logging to a file.
    var fileTarget = new FileTarget("file")
    {
      FileName = "${basedir}/logs/${date:format=yyyy-MM-dd}/app_${cached:${date:format=HHmmss}}.log",
      Layout = "${longdate} | ${level:uppercase=true} | ${logger} | ${message} ${exception:format=toString,StackTrace}",

      ArchiveAboveSize = 50485760, // 50 MB
      ArchiveSuffixFormat = "_{0:00}",
      MaxArchiveFiles = 10,
      EnableFileDelete = true
    };

    // Target for the Visual Studio debug window.
    var visualStudioTarget = new VisualStudioTarget()
    {
      Layout = "${level:uppercase=true} | ${logger:shortName=true} | ${message} ${exception:format=message}\n"
    };

    // Target for Godot.
    var godotTarget = new GodotTarget()
    {
      Layout = "${level:uppercase=true}: ${logger:shortName=true} | ${message} ${exception:format=message}"
    };

    // Logging rules and adding targets.
    config.AddRule(LogLevel.Trace, LogLevel.Fatal, fileTarget);
    config.AddRule(LogLevel.Debug, LogLevel.Fatal, visualStudioTarget);
    config.AddRule(LogLevel.Info, LogLevel.Fatal, godotTarget);

    // Apply configuration.
    LogManager.Configuration = config;
  }

  /// <summary>
  /// Enables or disables a specific logging level for all targets.
  /// </summary>
  /// <param name="level">The level for enable or disable.</param>
  /// <param name="enable">True for enable, False otherwise.</param>
  public static void SetLogLevel(LogLevel level, bool enable)
  {
    var config = CheckConfiguration();
    foreach (var rule in config.LoggingRules)
    {
      // Check if this rule has any enabled targets.
      bool hasEnabledTargets = false;
      foreach (var target in rule.Targets)
      {
        if (_currentEnabledLevelsByTarget.ContainsKey(target.Name) &&
            _currentEnabledLevelsByTarget[target.Name].Count > 0)
        {
          hasEnabledTargets = true;
          break;
        }
      }

      // Only modify rules with enabled targets. This avoids re-enabling targets that the user has previously disabled.
      if (hasEnabledTargets)
      {
        if (enable)
          rule.EnableLoggingForLevel(level);
        else
          rule.DisableLoggingForLevel(level);
      }
    }

    SaveCurrentLogLevels();
    LogManager.ReconfigExistingLoggers();
  }

  /// <summary>
  /// Sets the global minimum logging level.
  /// </summary>
  /// <param name="minLevel">The minimum log level.</param>
  public static void SetMinimumLogLevel(LogLevel minLevel)
  {
    var config = CheckConfiguration();
    foreach (var rule in config.LoggingRules)
    {
      // Check if this rule has any enabled targets
      bool hasEnabledTargets = false;
      foreach (var target in rule.Targets)
      {
        if (_currentEnabledLevelsByTarget.ContainsKey(target.Name) &&
            _currentEnabledLevelsByTarget[target.Name].Count > 0)
        {
          hasEnabledTargets = true;
          break;
        }
      }

      // Only modify rules with enabled targets
      if (hasEnabledTargets)
      {
        // First we deactivate all levels
        rule.DisableLoggingForLevels(LogLevel.Trace, LogLevel.Fatal);

        // Then we enable from the minimum level to Fatal
        for (int i = minLevel.Ordinal; i <= LogLevel.Fatal.Ordinal; i++)
        {
          rule.EnableLoggingForLevel(LogLevel.FromOrdinal(i));
        }
      }
    }

    SaveCurrentLogLevels();
    LogManager.ReconfigExistingLoggers();
  }

  /// <summary>
  /// Enables or disables a specific logging target.
  /// </summary>
  /// <param name="targetName">The name of the target for enabling or disabling.</param>
  /// <param name="enable">True for enabling. False otherwise.</param>
  public static void EnableTarget(string targetName, bool enable)
  {
    var config = CheckConfiguration();
    foreach (var rule in config.LoggingRules)
    {
      foreach (var target in rule.Targets)
      {
        if (target.Name == targetName)
        {
          if (!enable)
          {
            rule.DisableLoggingForLevels(LogLevel.Trace, LogLevel.Fatal);
          }
          else if (_currentEnabledLevelsByTarget.ContainsKey(targetName))
          {
            // Restore saved levels
            foreach (var level in _currentEnabledLevelsByTarget[targetName])
            {
              rule.EnableLoggingForLevel(level);
            }
          }
        }
      }
    }

    SaveCurrentLogLevels();
    LogManager.ReconfigExistingLoggers();
  }

  /// <summary>
  /// Disables all logging.
  /// </summary>
  /// <remarks>
  /// Useful for reducing log noise in production environments or for release builds.
  /// </remarks>
  public static void DisableAllLogging()
  {
    var config = CheckConfiguration();
    foreach (var rule in config.LoggingRules)
    {
      rule.DisableLoggingForLevels(LogLevel.Trace, LogLevel.Fatal);
    }
    LogManager.ReconfigExistingLoggers();
  }


  /// <summary>
  /// Configures the default logging behavior based on the build mode (debug or release).
  /// </summary>
  /// <param name="debug">True if running in debug mode, false for release mode.</param>
  /// <param name="disableAllLogging">If true and not in debug mode, disables all logging completely. 
  /// If false, only logs Error and Fatal levels in release mode. Default is true.</param>
  /// <remarks>
  /// In debug mode, all log levels from Trace to Fatal are enabled.
  /// In release mode, logging behavior depends on the <paramref name="disableAllLogging"/> parameter:
  /// - If true: All logging is completely disabled for optimal performance.
  /// - If false: Only Error and Fatal level messages are logged.
  /// This method should be typically called during application initialization to configure logging based on the build configuration.
  /// </remarks>
  public static void SetDefaultLoggingByBuildMode(bool debug, bool disableAllLogging = true)
  {
    if (debug)
    {
      SetMinimumLogLevel(LogLevel.Trace);
    }
    else
    {
      if (disableAllLogging)
      {
        DisableAllLogging(); //Completely disable the logging.
      }
      else
      {
        SetMinimumLogLevel(LogLevel.Error); //Just Error or Fatal level.
      }
    }
  }


  /// <summary>
  /// Enables only the specified logger or loggers that match the specified pattern and disables all others in the enabled targets.
  /// </summary>
  /// <param name="loggerNameOrPattern">Name of the logger to enable.</param>
  /// <param name="minLevel">Minimum log level for the enabled logger. If null, uses the originally saved levels.</param>
  /// <remarks>
  /// The loggerNameOrPattern parameter can be a specific logger name or a pattern with wildcards. Full logger name: "namespace.MyClass". Logger name with pattern: "namespace.MyClass*" or "*.MyClass".
  /// </remarks>
  public static void EnableOnlyLogger(string loggerNameOrPattern, LogLevel? minLevel = null)
  {
    var config = CheckConfiguration();

    // Save the active filter.
    lock (_lockObject)
    {
      _activeLoggerFilter = loggerNameOrPattern;
    }

    // Create new rules keeping only the enabled targets.
    var newRules = new List<LoggingRule>();

    // Applied the same logic as in SetMinimumLogLevel or SetLogLevel.
    foreach (var rule in config.LoggingRules)
    {
      // Check if this rule has any enabled targets.
      bool hasEnabledTargets = false;
      foreach (var target in rule.Targets)
      {
        if (_currentEnabledLevelsByTarget.ContainsKey(target.Name) &&
            _currentEnabledLevelsByTarget[target.Name].Count > 0)
        {
          hasEnabledTargets = true;
          break;
        }
      }

      // To process only rules with currently enabled targets. This avoids re-enabling targets that the user has previously disabled.
      if (hasEnabledTargets)
      {
        foreach (var targetName in rule.Targets)
        {
          var target = config.AllTargets.FirstOrDefault(t => t.Name == targetName.Name);
          if (target == null) continue;

          // Get the original saved levels for this target.
          var originalLevels = _enabledLevelsByTarget[targetName.Name];

          // Rule for the specific logger (enabled).
          var enabledRule = new LoggingRule(loggerNameOrPattern, target)
          {
            LoggerNamePattern = loggerNameOrPattern
          };

          if (minLevel != null)
          {
            // If a minimum level is specified, use that.
            for (int i = minLevel.Ordinal; i <= LogLevel.Fatal.Ordinal; i++)
            {
              enabledRule.EnableLoggingForLevel(LogLevel.FromOrdinal(i));
            }
          }
          else
          {
            // If not, use the original saved levels for this target.
            foreach (var level in originalLevels)
            {
              enabledRule.EnableLoggingForLevel(level);
            }
          }

          newRules.Add(enabledRule);

          // Rule to disable all other loggers.
          var disabledRule = new LoggingRule("*", target)
          {
            LoggerNamePattern = "*",
            Final = true
          };
          disabledRule.DisableLoggingForLevels(LogLevel.Trace, LogLevel.Fatal);

          newRules.Add(disabledRule);
        }
      }

    }

    // Replace the logging rules.
    config.LoggingRules.Clear();
    foreach (var rule in newRules)
    {
      config.LoggingRules.Add(rule);
    }

    // Apply changes.
    LogManager.ReconfigExistingLoggers();
  }

  /// <summary>
  /// Enables multiple specific loggers only in the enabled targets.
  /// </summary>
  /// <param name="loggerNames">List of logger names to enable.</param>
  /// <param name="minLevel">Minimum log level. If null, uses the originally saved levels.</param>
  public static void EnableOnlyLoggers(IEnumerable<string> loggerNames, LogLevel? minLevel = null)
  {
    var config = CheckConfiguration();

    var loggerList = loggerNames.ToList();

    lock (_lockObject)
    {
      _activeLoggerFilter = string.Join(", ", loggerList);
    }

    // Create new rules keeping only the enabled targets.
    var newRules = new List<LoggingRule>();

    // Applied the same logic as in SetMinimumLogLevel or SetLogLevel.
    foreach (var rule in config.LoggingRules)
    {
      // Check if this rule has any enabled targets.
      bool hasEnabledTargets = false;
      foreach (var target in rule.Targets)
      {
        if (_currentEnabledLevelsByTarget.ContainsKey(target.Name) &&
            _currentEnabledLevelsByTarget[target.Name].Count > 0)
        {
          hasEnabledTargets = true;
          break;
        }
      }
      if (hasEnabledTargets)
      {
        foreach (var targetName in rule.Targets)
        {
          var target = config.AllTargets.FirstOrDefault(t => t.Name == targetName.Name);
          if (target == null) continue;

          // Get the original saved levels for this target.
          var originalLevels = _enabledLevelsByTarget[targetName.Name];

          // Create a rule for each enabled logger.
          foreach (var loggerName in loggerList)
          {
            var enabledRule = new LoggingRule(loggerName, target)
            {
              LoggerNamePattern = loggerName
            };

            if (minLevel != null)
            {
              // If a minimum level is specified, use that.
              for (int i = minLevel.Ordinal; i <= LogLevel.Fatal.Ordinal; i++)
              {
                enabledRule.EnableLoggingForLevel(LogLevel.FromOrdinal(i));
              }
            }
            else
            {
              // If not, use the original saved levels for this target.
              foreach (var level in originalLevels)
              {
                enabledRule.EnableLoggingForLevel(level);
              }
            }

            newRules.Add(enabledRule);
          }

          // Rule to disable all other loggers.
          var disabledRule = new LoggingRule("*", target)
          {
            LoggerNamePattern = "*",
            Final = true
          };
          disabledRule.DisableLoggingForLevels(LogLevel.Trace, LogLevel.Fatal);

          newRules.Add(disabledRule);
        }
      }
    }
    // Replace the logging rules.
    config.LoggingRules.Clear();
    foreach (var rule in newRules)
    {
      config.LoggingRules.Add(rule);
    }

    LogManager.ReconfigExistingLoggers();
  }

  /// <summary>
  /// Enables all loggers from a specific namespace in the enabled targets.
  /// </summary>
  /// <param name="namespacePrefix">Namespace prefix (e.g., "RotaryChambers.Block").</param>
  /// <param name="minLevel">Minimum log level. If null, uses the originally saved levels.</param>
  public static void EnableOnlyNamespace(string namespacePrefix, LogLevel? minLevel = null)
  {
    string pattern = namespacePrefix.EndsWith("*") ? namespacePrefix : $"{namespacePrefix}*";
    EnableOnlyLogger(pattern, minLevel);
  }

  /// <summary>
  /// Gets the current active filter (if any).
  /// </summary>
  public static string? GetActiveLoggerFilter()
  {
    lock (_lockObject)
    {
      return _activeLoggerFilter;
    }
  }

  /// <summary>
  /// Checks if there is an active logger filter.
  /// </summary>
  public static bool HasActiveLoggerFilter()
  {
    lock (_lockObject)
    {
      return _activeLoggerFilter != null;
    }
  }

  /// <summary>
  /// Disables the logger filter and restores the default configuration.
  /// </summary>
  public static void DisableLoggerFilter()
  {
    lock (_lockObject)
    {
      _activeLoggerFilter = null;
    }

    RestoreDefaultLogging();
  }

  /// <summary>
  /// Lists all created loggers and shows which ones are active.
  /// </summary>
  public static void ShowLoggersStatus()
  {
    var logger = LogManager.GetLogger("LoggerFactory");

    logger.Info("=== Loggers Status ===");
    logger.Info($"Active filter: {_activeLoggerFilter ?? "None (all loggers enabled)"}");

    lock (_lockObject)
    {
      logger.Info($"Total loggers created: {_createdLoggers.Count}");

      foreach (var loggerName in _createdLoggers.OrderBy(x => x))
      {
        var nlogLogger = LogManager.GetLogger(loggerName);
        var isEnabled = nlogLogger.IsInfoEnabled || nlogLogger.IsDebugEnabled ||
                       nlogLogger.IsTraceEnabled || nlogLogger.IsWarnEnabled ||
                       nlogLogger.IsErrorEnabled || nlogLogger.IsFatalEnabled;

        var status = isEnabled ? "✓ ENABLED" : "✗ DISABLED";
        logger.Info($"  {status} - {loggerName}");
      }
    }
  }
}