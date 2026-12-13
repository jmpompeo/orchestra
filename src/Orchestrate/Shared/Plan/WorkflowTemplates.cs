using System.Text;
using Orchestrate.Shared.Assets;

namespace Orchestrate.Shared.Plan;

// turns embedded assets into the files that get written: policy and model placeholders filled in
public sealed class WorkflowTemplates(AssetStore assets)
{
    const string POLICY_MARKER = "{{WORKFLOW_POLICY}}";
    const string POLICY_ASSET = "global/shared/workflow-policy.md";
    const string MODELS_ASSET = "models.conf";

    public AssetStore Assets => assets;

    public string RenderWorkflowPolicy(string text)
    {
        if (!text.Contains(POLICY_MARKER, StringComparison.Ordinal))
        {
            throw OrchestrateException.Usage("Workflow policy marker missing from target asset.");
        }
        return text.Replace(POLICY_MARKER, assets.ReadText(POLICY_ASSET).Trim(), StringComparison.Ordinal);
    }

    public string RenderModels(string text)
    {
        foreach (var line in assets.ReadText(MODELS_ASSET).Split('\n'))
        {
            var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length == 2 && !pair[0].StartsWith('#'))
            {
                text = text.Replace("@@" + pair[0] + "@@", pair[1], StringComparison.Ordinal);
            }
        }
        return text;
    }

    public void AddAsset(List<PlannedFile> list, string source, string destination) =>
        list.Add(new PlannedFile(source, destination, assets.ReadBytes(source)));

    public void AddWorkflowAsset(List<PlannedFile> list, string source, string destination, bool mergeable = false) =>
        list.Add(new PlannedFile(source, destination, Encoding.UTF8.GetBytes(RenderWorkflowPolicy(assets.ReadText(source))), mergeable));

    public void AddTemplates(List<PlannedFile> list, string prefix, string root, string suffix)
    {
        foreach (var path in assets.Paths.Where(x => x.StartsWith(prefix, StringComparison.Ordinal) && x.EndsWith(suffix, StringComparison.Ordinal)))
        {
            var output = Path.GetFileName(path[..^suffix.Length]) + suffix.Replace(".tmpl", "");
            var rendered = RenderModels(assets.ReadText(path));
            list.Add(new PlannedFile(path, Path.Combine(root, output), Encoding.UTF8.GetBytes(rendered)));
        }
    }
}
