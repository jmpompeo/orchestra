using Orchestrate.Shared.Files;

namespace Orchestrate.Shared.Managed;

// adds, refreshes and removes the managed block in a file the user also edits
public static class InstructionBlocks
{
    // returns how many files changed: 0 or 1
    public static int Merge(string destination, string content, bool dryRun, TextWriter output)
    {
        if (!ManagedInstructionFile.TryRead(destination, output, out var text, out var hasBom))
        {
            return 0;
        }

        switch (ManagedBlock.Locate(text, out var start, out var length))
        {
            case BlockPresence.Malformed:
                output.WriteLine($"CONFLICT {destination}: unmatched Orchestra block markers; fix or remove them, then re-run.");
                return 0;
            case BlockPresence.Present:
                var updated = ManagedBlock.Replace(text, start, length, content);
                if (updated == text)
                {
                    output.WriteLine($"UNCHANGED {destination} (Orchestra block)");
                    return 0;
                }

                output.WriteLine($"UPDATE {destination} (Orchestra block only)");
                if (!dryRun)
                {
                    ManagedInstructionFile.WriteAtomic(destination, ManagedInstructionFile.Encode(updated, hasBom));
                }
                return 1;
            default:
                output.WriteLine($"APPEND {destination} (Orchestra block; your content is kept)");
                if (!dryRun)
                {
                    ManagedInstructionFile.WriteAtomic(destination, ManagedInstructionFile.Encode(ManagedBlock.Append(text, content), hasBom));
                }
                return 1;
        }
    }

    // the file is left alone when it sits behind a link or is not a plain file
    public static void Remove(string destination, string trustedRoot, bool dryRun, TextWriter output)
    {
        if (FileSafety.LinkedParent(destination, trustedRoot) || !FileSafety.TryExistingFile(destination, out var issue) || issue is not null)
        {
            return;
        }

        if (!ManagedInstructionFile.TryRead(destination, output, out var text, out var hasBom))
        {
            return;
        }

        if (ManagedBlock.Locate(text, out var start, out var length) != BlockPresence.Present)
        {
            return;
        }

        var remaining = ManagedBlock.Remove(text, start, length);
        if (remaining.Length == 0 && !hasBom && !ManagedBlock.PreservesEmptyFile(text, start, length))
        {
            output.WriteLine($"REMOVE {destination} (only held the Orchestra block)");
            if (!dryRun)
            {
                File.Delete(destination);
            }
            return;
        }

        output.WriteLine($"REMOVE Orchestra block from {destination}");
        if (!dryRun)
        {
            ManagedInstructionFile.WriteAtomic(destination, ManagedInstructionFile.Encode(remaining, hasBom));
        }
    }
}
