using System.Numerics;
using GenomeWorldEditor.Dx11.Interfaces;

namespace GenomeWorldEditor.Dx11.Rendering;

internal interface ISceneVisibility
{
    bool IsVisible(string name);
}

public sealed class ViewportContext
{
    public LoadedScene? Scene;
    public LoadedMeshData? PendingMesh;
    public LoadedScene? PendingScene;
    public LoadedMeshData? CurrentMesh;
    public byte[]? PendingDds;
    public bool PendingClear;
    public bool PendingGrid;
    public int PendingVertexItem = -1;
    public readonly List<StructureEdit> PendingStructure = new();
    public readonly List<int> PendingMoved = new();
    public readonly object Sync = new();

    public struct StructureEdit
    {
        public int Index;
        public bool Insert;
        public bool Terrain;
        public bool Water;
        public Vector3 Center;
        public float Radius;
        public byte Kind;
        public bool Captured;
    }
}

internal sealed class SceneState : IDrawTarget, ISceneVisibility
{
    private const string All = "drawAll";
    private readonly HashSet<string> elementNames;
    private string? selectedName;

    public ViewportContext Context { get; } = new();

    public SceneState(IEnumerable<DrawCommand> elements)
    {
        var commands = elements.ToArray();
        elementNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var command in commands)
        {
            if (string.Equals(command.Name, All, StringComparison.OrdinalIgnoreCase) || !elementNames.Add(command.Name))
                throw new ArgumentException($"Duplicate or reserved draw command: '{command.Name}'.", nameof(elements));
        }

        Commands = Array.AsReadOnly([.. commands, new DrawCommand(All, "Draw all")]);
        selectedName = All; // default: draw everything
    }

    public IReadOnlyList<DrawCommand> Commands { get; }

    public bool IsVisible(string name)
        => selectedName == All || StringComparer.OrdinalIgnoreCase.Equals(selectedName, name);

    public void SetDrawObject(string name)
    {
        if (StringComparer.OrdinalIgnoreCase.Equals(name, All))
            selectedName = All;
        else if (elementNames.Contains(name))
            selectedName = name;
        else
            throw new ArgumentException($"Unknown draw command: '{name}'.", nameof(name));
    }
}
