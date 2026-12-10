// Stand-ins for Unity 6.5+ attributes used by linked Unity files (Unity.Scripting.LifecycleManagement).
// Only compiled into the .NET test projects; inside Unity the real attributes are used.
namespace Unity.Scripting.LifecycleManagement;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event, AllowMultiple = true)]
internal sealed class AutoStaticsCleanupAttribute : Attribute;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event, AllowMultiple = true)]
internal sealed class NoAutoStaticsCleanupAttribute : Attribute;
