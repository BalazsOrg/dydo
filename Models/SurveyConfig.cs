namespace DynaDocs.Models;

using System.Text.Json.Serialization;

/// <summary>The numbers of <c>dydo survey board</c> an adopting project may change.</summary>
public class SurveyConfig
{
    /// <summary>How many days a should may stay open under a Done parent before the board lists it as a finding.</summary>
    [JsonPropertyName("shouldDays")]
    public int? ShouldDays { get; set; }
}
