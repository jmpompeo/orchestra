namespace Orchestrate.Features.InitProject;

// turns a skill into a Cursor command: front matter dropped, the validate script path pointed at the project copy
public static class CursorCommandGenerator
{
    public static string FromSkill(string name, string skillMarkdown)
    {
        var body = skillMarkdown.Replace("\r\n", "\n");
        if (body.StartsWith("---\n", StringComparison.Ordinal))
        {
            var close = body.IndexOf("\n---\n", 4, StringComparison.Ordinal);
            if (close >= 0)
            {
                body = body[(close + 5)..];
            }
        }

        if (name == "agentic-feature-delivery")
        {
            body = body.Replace("`scripts/validate.mjs`", "`.cursor/orchestra/validate.mjs`", StringComparison.Ordinal);
        }
        return $"---\ndescription: {name} workflow\n---\n\n# {name}\n\n{body.Trim()}\n";
    }
}
