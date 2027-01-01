using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.XPath;

namespace XsltDebugger.DebugAdapter;

public static class XsltEngineManager
{
    public const int ThreadId = 1;

    public static IXsltEngine? ActiveEngine { get; set; }

    public static (string file, int line)? LastStop { get; private set; }

    public static DebugStopReason LastStopReason { get; private set; } = DebugStopReason.Breakpoint;
    public static XPathNavigator? LastContext { get; private set; }

    // XSLT Variables storage
    public static Dictionary<string, object?> Variables { get; private set; } = new();

    // XSLT Stylesheet namespaces (prefix -> URI mapping)
    public static Dictionary<string, string> StylesheetNamespaces { get; private set; } = new();

    /// <summary>
    /// When set, engines write transform result output here instead of the default file path.
    /// Used by CliTransformRunner to route output to stdout or a file.
    /// </summary>
    public static TextWriter? OutputWriter { get; set; }

    /// <summary>
    /// Human-readable description of where OutputWriter points (e.g. "stdout" or a file path).
    /// Used in log messages so engines don't say "stdout" when writing to a file.
    /// </summary>
    public static string OutputWriterDescription { get; set; } = "stdout";

    /// <summary>
    /// Result file path from the launch configuration. Null means the default out/&lt;stylesheet&gt;.out.*.
    /// Ignored when OutputWriter is set.
    /// </summary>
    public static string? OutputPath { get; set; }

    public static bool DebugEnabled { get; private set; } = true;
    public static LogLevel CurrentLogLevel { get; private set; } = LogLevel.Log;

    // Convenience properties for checking log levels
    public static bool IsLogEnabled => CurrentLogLevel >= LogLevel.Log;
    public static bool IsTraceEnabled => CurrentLogLevel >= LogLevel.Trace;
    public static bool IsTraceAllEnabled => CurrentLogLevel >= LogLevel.TraceAll;

    // Legacy property for backward compatibility
    public static bool TraceEnabled => IsTraceEnabled;

    public static event Action<string, int, DebugStopReason>? EngineStopped;

    public static event Action<string>? EngineOutput;

    public static event Action<int>? EngineTerminated;

    public static void SetDebugFlags(bool debug, LogLevel logLevel)
    {
        DebugEnabled = debug;
        CurrentLogLevel = logLevel;
        if (IsTraceEnabled)
        {
            NotifyOutput($"[trace] Debug flags set: debug={debug}, logLevel={logLevel}");
        }
    }

    public static void NotifyStopped(string file, int line, DebugStopReason reason, XPathNavigator? context)
    {
        if (!DebugEnabled)
        {
            return;
        }

        LastStop = (file, line);
        LastStopReason = reason;
        LastContext = context?.Clone();

        if (TraceEnabled)
        {
            NotifyOutput($"[trace] Stopped at {file}:{line}, reason={reason}");
        }

        EngineStopped?.Invoke(file, line, reason);
    }

    public static void UpdateContext(XPathNavigator? context)
    {
        LastContext = context?.Clone();
        if (TraceEnabled)
        {
            NotifyOutput($"[trace] XsltEngineManager.UpdateContext: LastContext={(LastContext != null ? $"SET to {LastContext.Name}" : "set to NULL")}");
        }
    }

    public static void UpdateCurrentLine(string file, int line)
    {
        // Update LastStop to track the current executing line (not just when paused)
        // This allows inline C# methods to report the XSLT line that called them
        LastStop = (file, line);
    }

    public static void NotifyOutput(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            EngineOutput?.Invoke(message);
        }
    }

    public static void NotifyTerminated(int exitCode)
    {
        EngineTerminated?.Invoke(exitCode);
    }

    public static void StoreVariable(string name, object? value)
    {
        Variables[name] = value;
        if (IsTraceAllEnabled)
        {
            NotifyOutput($"[traceall] Variable stored: ${name} = {FormatValue(value)}");
        }
    }

    public static void ClearVariables()
    {
        Variables.Clear();
        if (IsTraceAllEnabled)
        {
            NotifyOutput("[traceall] Variables cleared");
        }
    }

    public static void RegisterStylesheetNamespaces(Dictionary<string, string> namespaces)
    {
        StylesheetNamespaces = new Dictionary<string, string>(namespaces);
        if (IsTraceEnabled)
        {
            var count = namespaces.Count;
            NotifyOutput($"[trace] Registered {count} stylesheet namespace(s)");
        }
    }

    public static void ClearStylesheetNamespaces()
    {
        StylesheetNamespaces.Clear();
        if (IsTraceAllEnabled)
        {
            NotifyOutput("[traceall] Stylesheet namespaces cleared");
        }
    }

    private static string FormatValue(object? value)
    {
        if (value == null) return "null";
        if (value is XPathNodeIterator iter) return $"{iter.Count} nodes";
        var str = value.ToString() ?? "null";
        return str.Length > 100 ? str.Substring(0, 100) + "..." : str;
    }

    public static void Reset()
    {
        LastStop = null;
        LastStopReason = DebugStopReason.Breakpoint;
        LastContext = null;
        DebugEnabled = true;
        CurrentLogLevel = LogLevel.Log;
        ClearVariables();
        ClearStylesheetNamespaces();
        OutputWriter = null;
        OutputWriterDescription = "stdout";
        OutputPath = null;
    }
}

public enum DebugStopReason
{
    Breakpoint,
    Entry,
    Step
}

public enum LogLevel
{
    None = 0,      // Silent - only errors
    Log = 1,       // General execution events
    Trace = 2,     // Detailed troubleshooting
    TraceAll = 3   // Full XPath value tracking
}
