namespace DynaDocs.Services.Survey;

internal sealed record SurveyFinding(string Kind, string Key, string Title, string Reason)
{
    public override string ToString() => $"{Kind} {Key} {Title} — {Reason}";
}
