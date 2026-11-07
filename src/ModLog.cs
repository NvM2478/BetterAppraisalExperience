using UnityEngine;

namespace BetterAppraisalExperience;

internal static class ModLog
{
    private const string Prefix = "[BetterAppraisalExperience] ";

    internal static void Info(string message) => Debug.Log(Prefix + message);

    internal static void Warn(string message) => Debug.LogWarning(Prefix + message);

    internal static void Error(string message) => Debug.LogError(Prefix + message);
}
