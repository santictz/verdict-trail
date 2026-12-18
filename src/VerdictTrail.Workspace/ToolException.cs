namespace VerdictTrail.Workspace;

/// <summary>The tool itself could not do its job, so there is no verdict about the code.</summary>
public sealed class ToolException(string message, Exception? innerException = null)
    : Exception(message, innerException);
