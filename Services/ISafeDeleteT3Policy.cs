namespace DynaDocs.Services;

internal interface ISafeDeleteT3Policy
{
    // Null means the settings were read and the path is in none of T3's folders.
    T3Claim? Claim(string path);
}
