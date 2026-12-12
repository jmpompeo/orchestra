using System.Text;
using Orchestrate.Shared.Files;
using Orchestrate.Shared.Managed;
using Orchestrate.Shared.Ownership;

namespace Orchestrate.Shared.Plan;

// how a plan is applied. OnlyMissing creates absent files and reports every existing one as a conflict
public sealed record ApplyMode(bool DryRun, bool Backup, bool OnlyMissing);

// walks a plan file by file, printing one line each, and never overwrites what it does not own
public sealed class PlanApplier(TextWriter output, TimeProvider clock)
{
    // returns how many files were created, updated or replaced
    public int Apply(IReadOnlyList<PlannedFile> plan, StateDocument state, ApplyMode mode, string trustedRoot)
    {
        var changed = 0;
        foreach (var file in plan)
        {
            changed += ApplyFile(file, state, mode, trustedRoot);
        }
        return changed;
    }

    int ApplyFile(PlannedFile file, StateDocument state, ApplyMode mode, string trustedRoot)
    {
        var destination = Path.GetFullPath(file.Destination);
        var wanted = FileHash.Of(file.Content);
        if (FileSafety.LinkedParent(destination, trustedRoot))
        {
            output.WriteLine($"CONFLICT {destination}: a parent directory is a symbolic link or reparse point");
            return 0;
        }

        if (!FileSafety.TryExistingFile(destination, out var unsafeIssue))
        {
            return Create(file, destination, wanted, state, mode);
        }

        if (unsafeIssue is not null)
        {
            output.WriteLine($"CONFLICT {destination}: {unsafeIssue}");
            return 0;
        }
        return ApplyExisting(file, destination, wanted, state, mode);
    }

    int Create(PlannedFile file, string destination, string wanted, StateDocument state, ApplyMode mode)
    {
        output.WriteLine($"CREATE {destination}");
        if (!mode.DryRun)
        {
            FileSafety.Write(destination, file.Content);
        }

        if (!mode.OnlyMissing)
        {
            state.Files[destination] = wanted;
        }
        return 1;
    }

    int ApplyExisting(PlannedFile file, string destination, string wanted, StateDocument state, ApplyMode mode)
    {
        var actual = FileHash.OfFile(destination);
        if (actual == wanted)
        {
            output.WriteLine($"UNCHANGED {destination}");
            // kept from previous implementation: matching content proves no ownership. in particular a
            // legacy-installer result stays unowned until the user explicitly backs it up and replaces it with this CLI
            if (!mode.OnlyMissing && state.Files.ContainsKey(destination))
            {
                state.Files[destination] = wanted;
            }
            return 0;
        }

        if (mode.OnlyMissing)
        {
            output.WriteLine($"CONFLICT {destination}: exists; merge manually, then keep your version.");
            return 0;
        }

        if (state.Files.TryGetValue(destination, out var owned) && actual == owned)
        {
            output.WriteLine($"UPDATE {destination}");
            if (!mode.DryRun)
            {
                FileSafety.Write(destination, file.Content);
            }

            state.Files[destination] = wanted;
            return 1;
        }

        if (file.Mergeable && !mode.Backup && !state.Files.ContainsKey(destination))
        {
            return InstructionBlocks.Merge(destination, Encoding.UTF8.GetString(file.Content), mode.DryRun, output);
        }

        if (!mode.Backup)
        {
            output.WriteLine($"CONFLICT {destination}: existing file is not unchanged CLI-owned. Re-run with --backup or merge manually.");
            return 0;
        }
        return Replace(file, destination, wanted, state, mode);
    }

    int Replace(PlannedFile file, string destination, string wanted, StateDocument state, ApplyMode mode)
    {
        var backupPath = NextBackup(destination);
        // kept from previous implementation: both lines come from one write, so the break between them is a bare \n
        output.WriteLine($"BACKUP {destination} -> {backupPath}\nREPLACE {destination}");
        if (!mode.DryRun)
        {
            File.Move(destination, backupPath);
            FileSafety.Write(destination, file.Content);
        }

        state.Files[destination] = wanted;
        return 1;
    }

    string NextBackup(string path)
    {
        var basePath = path + ".backup." + clock.GetUtcNow().ToString("yyyyMMddHHmmss");
        var n = 0;
        while (File.Exists(n == 0 ? basePath : basePath + "." + n))
        {
            n++;
        }
        return n == 0 ? basePath : basePath + "." + n;
    }
}
