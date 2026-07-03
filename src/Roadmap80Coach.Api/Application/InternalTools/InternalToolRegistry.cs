namespace Roadmap80Coach.Api.Application.InternalTools;

public sealed class InternalToolRegistry : IInternalToolRegistry
{
    private readonly Dictionary<string, IInternalTool> _toolsByName;
    private readonly Dictionary<string, IInternalTool> _toolsByCapability;

    public InternalToolRegistry(IEnumerable<IInternalTool> tools)
    {
        _toolsByName = tools.ToDictionary(
            x => x.Definition.Name,
            StringComparer.OrdinalIgnoreCase);
        _toolsByCapability = _toolsByName.Values
            .GroupBy(x => x.Definition.Capability, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                x => x.Key,
                x => x.First(),
                StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<ToolDefinition> All => _toolsByName.Values
        .Select(x => x.Definition)
        .ToArray();

    public ToolDefinition? Find(string name)
    {
        return FindTool(name)?.Definition;
    }

    public ToolDefinition? FindByCapability(string capability)
    {
        return _toolsByCapability.TryGetValue(capability, out var tool)
            ? tool.Definition
            : null;
    }

    public IInternalTool? FindTool(string name)
    {
        return _toolsByName.TryGetValue(name, out var tool) ? tool : null;
    }
}
