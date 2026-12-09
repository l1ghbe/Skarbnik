namespace Skarbnik.Core.Live;

/// <summary>
/// Whether anyone is watching live updates right now. The demo generator only runs while someone is, so an idle
/// demo server does not keep growing its data (SPEC F9).
/// </summary>
public interface ILiveAudience
{
    bool HasListeners { get; }
}
