namespace SakuraHUD.Core.Metrics;

// Holds a finished session's summary on screen briefly, then fades it out —
// pure flavor, no interaction needed (unlike TutorialController, nothing here
// reacts to user input).
public sealed class SessionCardController
{
    private const double DisplaySeconds = 6.0;
    private const double FadeSeconds    = 1.2;

    private SessionSummary? _summary;
    private DateTime        _shownAt;

    public void Show(SessionSummary summary)
    {
        _summary = summary;
        _shownAt = DateTime.UtcNow;
    }

    public (SessionSummary Summary, float Alpha)? Tick()
    {
        if (_summary is not { } s) return null;

        double elapsed = (DateTime.UtcNow - _shownAt).TotalSeconds;
        if (elapsed > DisplaySeconds)
        {
            _summary = null;
            return null;
        }

        double remaining = DisplaySeconds - elapsed;
        float alpha = remaining < FadeSeconds ? (float)(remaining / FadeSeconds) : 1f;
        return (s, alpha);
    }
}
