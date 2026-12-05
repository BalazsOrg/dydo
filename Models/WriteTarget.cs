namespace DynaDocs.Models;

public readonly record struct WriteTarget(string Path, WriteTargetKind Kind)
{
    /// <summary>Whether the write can bring a new file into being; Update and Delete never do.</summary>
    public bool MayCreate => Kind is not (WriteTargetKind.Update or WriteTargetKind.Delete);

    public bool FromPatch => Kind != WriteTargetKind.ToolPath;
}
