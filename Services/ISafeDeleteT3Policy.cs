namespace DynaDocs.Services;

internal interface ISafeDeleteT3Policy
{
    T3Claim? Claim(string path);
}
