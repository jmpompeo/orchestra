namespace Orchestrate.Features.Heartbeat;

static class EventVerb
{
    const int MAX_TASK_LENGTH = 128;
    const int MAX_REASON_LENGTH = 4096;

    public static int Run(HeartbeatContext ctx, string file, HeartbeatArgs args)
    {
        var task = args.Require("task");
        if (string.IsNullOrWhiteSpace(task) || task.Length > MAX_TASK_LENGTH || task.Any(char.IsControl))
        {
            throw new ArgumentException("--task must be a nonempty ID of at most 128 characters.");
        }

        var status = args.Require("status");
        if (status is not ("started" or "finished" or "blocked" or "failed"))
        {
            throw new ArgumentException("--status must be started, finished, blocked, or failed.");
        }

        var reason = args.Require("reason");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > MAX_REASON_LENGTH)
        {
            throw new ArgumentException("--reason must be nonempty and at most 4096 characters.");
        }

        var total = args.Has("total-tasks") ? args.PositiveInt("total-tasks") : (int?)null;
        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        if (total is not null && total < state.TotalTasks)
        {
            throw new ArgumentException("--total-tasks cannot decrease the task count.");
        }

        if (total is not null)
        {
            state.TotalTasks = total.Value;
        }

        var at = ctx.Now;
        if (status == "started" && state.StartedAt is null)
        {
            state.StartedAt = at;
        }

        state.Events.Add(new HeartbeatEvent { Task = task, Status = status, Reason = reason, At = at });
        HeartbeatStore.Write(file, state, overwrite: true);
        return 0;
    }
}
