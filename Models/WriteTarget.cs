namespace DynaDocs.Models;

public readonly record struct WriteTarget(string Path, WriteTargetKind Kind)
{
    public bool MayCreate => Kind is not (WriteTargetKind.Update or WriteTargetKind.Delete);

    public bool FromPatch => Kind != WriteTargetKind.ToolPath;
}
