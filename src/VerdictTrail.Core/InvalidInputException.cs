namespace VerdictTrail.Core;

/// <summary>An input file is malformed or inconsistent, so no verdict can be produced from it.</summary>
public sealed class InvalidInputException(string message, Exception? innerException = null)
    : Exception(message, innerException);
