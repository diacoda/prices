namespace consumer.Observability.Tracing;

using System.Diagnostics;
public static class ActivityHelper
{
    public static Activity? StartActivity(ActivitySource source, string name, ActivityKind kind = ActivityKind.Internal)
    {
        var activity = source.StartActivity(name, kind);
        if (activity != null)
        {
            activity.SetTag(StandardTags.SpanName, name);
        }
        return activity;
    }
}

