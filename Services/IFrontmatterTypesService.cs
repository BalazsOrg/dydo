namespace DynaDocs.Services;

public interface IFrontmatterTypesService
{
    IReadOnlyList<string> GetValidTypes();
}
