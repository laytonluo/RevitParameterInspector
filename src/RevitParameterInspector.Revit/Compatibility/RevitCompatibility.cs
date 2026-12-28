using Autodesk.Revit.DB;

namespace RevitParameterInspector.Revit.Compatibility;

/// <summary>
/// Single seam for Revit-version differences (HANDOFF Section 7). Revit 2024 changed
/// <see cref="ElementId"/> storage from 32-bit (<c>IntegerValue</c>, <c>ElementId(int)</c>) to
/// 64-bit (<c>Value</c>, <c>ElementId(long)</c>); Revit 2022/2023 only have the 32-bit members.
/// All id reads/writes in the add-in must go through here instead of touching
/// <c>.Value</c>/<c>.IntegerValue</c> directly. Future version-specific quirks should be added
/// here rather than scattered across readers/builders.
/// </summary>
public static class RevitCompatibility
{
#if REVIT2024_OR_GREATER
    public static long GetIdValue(ElementId id) => id.Value;

    public static ElementId CreateElementId(long value) => new(value);
#else
    public static long GetIdValue(ElementId id) => id.IntegerValue;

    public static ElementId CreateElementId(long value) => new(checked((int)value));
#endif
}
