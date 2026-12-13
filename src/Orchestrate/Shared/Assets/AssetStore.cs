using System.Reflection;
using System.Text;

namespace Orchestrate.Shared.Assets;

// the workflow files embedded in the exe: global/, skills/, project-template/ and models.conf
public sealed class AssetStore
{
    const string PREFIX = "Orchestrate.Assets/";
    const string SKILLS = "skills/";
    const string SKILL_FILE = "/SKILL.md";

    readonly Assembly _assembly = typeof(AssetStore).Assembly;
    readonly Dictionary<string, string> _resourceNames;

    public AssetStore()
    {
        _resourceNames = _assembly.GetManifestResourceNames()
            .Select(name => (Name: name, Path: name.Replace('\\', '/')))
            .Where(resource => resource.Path.StartsWith(PREFIX, StringComparison.Ordinal))
            .ToDictionary(resource => resource.Path[PREFIX.Length..], resource => resource.Name, StringComparer.Ordinal);
    }

    public IReadOnlyList<string> Paths => _resourceNames.Keys.Order(StringComparer.Ordinal).ToArray();

    public IReadOnlyList<string> SkillNames => Paths
        .Where(path => path.StartsWith(SKILLS, StringComparison.Ordinal) && path.EndsWith(SKILL_FILE, StringComparison.Ordinal))
        .Select(path => path.Split('/')[1])
        .Distinct(StringComparer.Ordinal)
        .Order()
        .ToArray();

    public byte[] ReadBytes(string path)
    {
        if (!_resourceNames.TryGetValue(path.Replace('\\', '/'), out var resourceName))
        {
            throw OrchestrateException.Usage($"Embedded asset not found: {path}");
        }

        using var stream = _assembly.GetManifestResourceStream(resourceName)
            ?? throw OrchestrateException.Usage($"Embedded asset not found: {path}");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    public string ReadText(string path) => Encoding.UTF8.GetString(ReadBytes(path));
}
