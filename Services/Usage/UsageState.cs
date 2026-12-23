namespace DynaDocs.Services.Usage;

/// <summary>Whether an account can take work now, in the order an agent should look at them.</summary>
internal enum UsageState
{
    /// <summary>Every reported window has at least 20% left.</summary>
    Room,

    /// <summary>A window is below 20%, where spec R14 skips the vendor unless every vendor is.</summary>
    Low,

    /// <summary>The longest window's quota was not reported.</summary>
    Unknown,

    /// <summary>A window is spent, or the proxy is cooling the account down.</summary>
    Out,
}
