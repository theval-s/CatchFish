using System.Threading.Tasks;

/// <summary>Defines what the results screen offers after the run has finished.</summary>
public interface IFishingResultsFlow
{
    string ContinueLabel { get; }
    string ResultsNotice { get; }
    Task<bool> ContinueAsync();
}
