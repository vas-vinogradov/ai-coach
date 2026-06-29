namespace Roadmap80Coach.Api.Tools;

public interface IDomainToolRegistry
{
    IReadOnlyCollection<IDomainTool> All { get; }
    IDomainTool? Find(string toolName);
}

public sealed class DomainToolRegistry : IDomainToolRegistry
{
    private readonly Dictionary<string, IDomainTool> _tools;

    public DomainToolRegistry(IEnumerable<IDomainTool> tools)
    {
        _tools = tools.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<IDomainTool> All => _tools.Values.ToArray();

    public IDomainTool? Find(string toolName)
    {
        return _tools.TryGetValue(toolName, out var tool) ? tool : null;
    }
}
