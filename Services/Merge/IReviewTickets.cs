namespace DynaDocs.Services.Merge;

/// <summary>Where <c>dydo merge</c> reads the Review ticket a PASS names.</summary>
internal interface IReviewTickets
{
    /// <summary>The ticket with every comment on it; one that cannot be read in full refuses the merge (<see cref="MergeStop"/>).</summary>
    ReviewTicket Read(string key);
}
