# LoggingForGodot
LoggingForGodot is a logging utility written in C# for the Godot Engine that provides a wrapper for logging functions using NLog, making it easier to debug and monitor your game or application when you are using C# as the development language.

It uses NLog as the underlying logging library, which is a popular and powerful logging framework for .NET applications. LoggingForGodot provides a simple and intuitive API to configure and use NLog in your Godot projects, allowing you to log messages at different levels (Trace, Debug, Info, Warn, Error, Fatal) and to different targets (Godot output console, Visual Studio debug window, file logging).

The version of NLog used is 6.0.7, but it can be updated to the latest version if needed.

This is intended to work with the .NET version of Godot (C#).

## Features
- Simple and intuitive API for configuring and using NLog at different levels (Trace, Debug, Info, Warn, Error, Fatal).
- All the necessary code to integrate NLog into Godot projects using C#.
- Enable and disable levels, loggers and targets using simple functions.
- 3 logging targets configured:
    - Target for Godot. Levels Info to Fatal.
    - Target for the Visual Studio debug window. Levels Debug to Fatal.
    - Target for logging to a file. Levels Trace to Fatal.

## Development
Three main files are used: an ILogging interface, a LoggerService, and a LoggerFactory.

### ILogging
The ILogging interface represents an abstraction layer that separates “what” you want to do (log information) from “how” you do it (the specific implementation of logging).
- By using the ILogging interface in different classes, the specific implementation of the logging system is decoupled from the business logic. The code does not depend directly on NLog, but on an abstract interface. This decoupling means that the logging implementation can change (for example, switch from NLog to Serilog or any other library) without modifying any of the classes that use the logger.
- Facilitates unit testing. Simulated implementations (mocks) of the logger can be easily created for unit testing.
- There is consistency throughout the application because the ILogging interface defines how to interact with the logging system. This ensures that all classes in the game use the same methods and conventions for logging messages.

### LoggerService
LoggerService is a class that implements the ILogging interface and acts as an adapter between the code and the NLog library. Its purpose is to:
1. Adapt NLog to the interface: It translates calls to ILogging methods to the corresponding NLog methods.
2. Simplify the use of logging: Provides methods with more intuitive and specific names (LogInformation, LogError, etc.).
3. Encapsulate the dependency on NLog: The game code actually depends on ILogging, not directly on NLog, facilitating future changes in the implementation.

Key points of LoggerService:

- _logger field: Holds a reference to a NLog logger.
- Constructors: Accepts an existing NLog logger or creates a new one from a name.
- Method implementation: Each ILogging method calls the corresponding method in NLog:
  - LogDebug → _logger.Debug
  - LogInformation → _logger.Info
  - LogWarning → _logger.Warn
  - LogError → _logger.Error
  - LogFatal → _logger.Fatal

### LoggerFactory
LoggerFactory is a static class that acts as a “factory” for creating logger instances. Its main purpose is:

1. Centralize logging configuration: Configure NLog once at application startup using the static constructor.
2. Provide a unified interface for obtaining loggers: It offers methods for creating instances of LoggerService that implement the ILogging interface.
3. Hide configuration complexity: It encapsulates all the configuration details of NLog, so that the rest of the code does not have to worry about how the logging system is configured.
4. Provides methods to enable or disable logging targets and set log levels in an easy way.

## Targets
The logging system has three targets configured:
1. Godot Output. It is used to log messages directly to the Godot output console. It is created in GodotTarget class and it is used when Godot itself launches the game.
2. Visual Studio Debug Window. It is used to log messages to the Visual Studio debug output window. It is created in VisualStudioTarget class and it is used when Visual Studio launches the game.
3. File Logging. It is used to log messages to a file on disk. It is created using FileTarget class from NLog. It is used from Godot or Visual Studio..

It is possible to enable or disable each target individually using the EnableTarget method in LoggerFactory. See [[Example of usage]], [[Enable and disable logging]] and [[Filter by class name]] sections for more details.

## Installation
Currently, there are 3 ways to use LoggingForGodot in your Godot project.

1. **DLL integration**:
   - Download the source code from the repository.
   - Open the solution in Visual Studio.
   - Compile the LoggingForGodot project to generate the DLL file.
   - Reference the DLL in your Godot project settings in Visual Studio to ensure it is included during compilation.
   - Ensure that you have NLog installed in your project. You can do this by adding the NLog and NLog.extensions.Logging NuGet packages to your project.
   - You can download directly the DLL from the releases section when it is published.

2. **Project Reference**:
   - Download the source code from the repository.
   - Add the project to your Godot project solution in Visual Studio.
        - If you have both your Godot project in Visual Studio and the LoggingForGodot project in the same solution, you can add a project reference to LoggingForGodot from your Godot project. This way, any changes made to LoggingForGodot will be automatically reflected in your Godot project.
   - Ensure that you have NLog installed in your project. You can do this by adding the NLog and NLog.extensions.Logging NuGet packages to your project.

3. **Manual Integration**:
   - Download the source code from the repository.
   - Add the source files (ILogging.cs, LoggerService.cs, LoggerFactory.cs, GodotTarget.cs, VisualStudioTarget.cs) to your Godot project.
   - Ensure that you have NLog installed in your project. You can do this by adding the NLog and NLog.extensions.Logging NuGet packages to your project.

4. **NuGet Package** (when available):
   - When a NuGet package is published, you can add it to your Godot project using the NuGet Package Manager in Visual Studio or by editing your project file to include the package reference. **Right now is not available**.


## Configuration
The configuration of the logging system is done in the static constructor of the LoggerFactory class, calling to ConfigureNLog. This constructor is executed only once when the application starts, ensuring that the logging system is properly configured before any logging occurs.
Right now, the configuration is set to log to the three targets (Godot, Visual Studio and file) with different levels. You can modify the configuration in the ConfigureNLog method in LoggerFactory.cs to suit your needs. 

The logs are stored in a "logs" folder in the debug directory of the project. A folder is created every day with the format yyyy-MM-dd nad the log files are created for each execution of the game, stored in that folder.  Each log file is named with the format "app_HHmmss.log", where the timestamp corresponds to the moment when the game was launched. This way, you can easily find and organize your log files based on the date and time of execution.

## Removing older folders
A function called CleanupOldLogFolders could be called during game initialization to remove log folders that are older than a specified number of days. This helps to manage disk space and keep the log directory organized by automatically deleting old log folders that are no longer needed.

## Example of usage
When your Godot project starts, you can enable or disable logging targets as needed.
```csharp
using LoggingForGodot;

public partial class Main : Node2D
{
  public Main()
  {    
    LoggerFactory.EnableTarget("file", false); // Example of disabling the file target by default to avoid writing a lot of info in the logs.
    LoggerFactory.CleanupOldLogFolders(3); //Maintains only the log folders of the last 3 days, deleting the older ones.
  }
}
```
For logging messages, you can create a logger for each class using the LoggerFactory.CreateLogger<T>() method. Here is an example of how to use the logging system in a class:

```csharp
// Creating a logger for a specific class
private readonly ILogging _logger = LoggerFactory.CreateLogger<MyClass>();

// Logging messages at different levels
_logger.LogTrace("This is a trace message.");
_logger.LogDebug("This is a debug message.");
_logger.LogInformation("This is an informational message.");
_logger.LogWarning("This is a warning message.");
_logger.LogError("This is an error message.");
_logger.LogFatal("This is a fatal error message.");
```

## Enable and disable logging
The ability to enable and disable logging in different modes has been added. Here is an example of the functions created.

```
// Example of usage:
LoggerFactory.DisableAllLogging(); // Disables all logging
LoggerFactory.SetMinimumLogLevel(LogLevel.Warn); // Only Warning, Error and Fatal
LoggerFactory.EnableTarget("file", false); // Disables logging to file
LoggerFactory.EnableTarget("file", true); // Enables logging to file
LoggerFactory.EnableTarget("Godot", false); // Disables logging to Godot
LoggerFactory.SetLogLevel(LogLevel.Debug, false); // Specifically disables Debug messages for all targets.
```
## Filter by class name
It is possible to filter logging by class name using the functions:
- EnableOnlyLogger. Enables only the specified logger or loggers that match the specified pattern and disables all others in the enabled targets
- EnableOnlyLoggers. Enables multiple specific loggers only in the enabled targets.
- EnableOnlyNamespace. Enables all loggers from a specific namespace in the enabled targets

It can be added a call to these functions after enabling or disabling logging.

Here is an example of the usage.
```
LoggerFactory.EnableOnlyLogger("MyNamespace.MyClass*"); //Enables all the classes that start with MyClass in the MyNamespace namespace and disables all the others.
LoggerFactory.EnableOnlyLogger("MyNamespace.MyClass"); //Enables just MyNamespace.MyClass and disables all the others.
LoggerFactory.EnableOnlyLoggers(new[]
{
  "MyNamespace.ClassExample*",
  "MyNamespace.MyClass"
});
// The last call enables all the classes that start with ClassExample in the MyNamespace namespace and just the MyClass class in the MyNamespace namespace, disabling all the others. 
```