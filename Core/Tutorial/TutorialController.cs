namespace SakuraHUD.Core.Tutorial;

// Drives the first-launch mascot intro: a few short speech-bubble steps that
// teach drag / right-click / lock in-universe instead of a README. Steps
// auto-advance on a timer, but also advance early the moment the user actually
// performs the taught action, so the tutorial gets out of the way fast for
// anyone who explores on their own.
public sealed class TutorialController
{
    private static readonly string[] Steps =
    [
        "Hi! I'm yours now~ \U0001F495\nDrag me anywhere\non your screen!",
        "Right-click me for\nthemes, size & the\nlock toggle~",
        "All set! I'll keep an\neye on your system.\nHave fun! \U0001F338"
    ];

    private const double StepSeconds    = 6.0;
    // Floor before a reactive dismiss (drag/right-click) is allowed to fire, so a
    // step can't be skipped before the user has had any real chance to read it —
    // without this, doing the taught action within the first instant (e.g. testing
    // drag immediately after launch) advances the step before it's perceived at all.
    private const double MinStepSeconds = 1.3;

    private int      _step = -1;
    private DateTime _stepStarted;

    public bool Active => _step >= 0 && _step < Steps.Length;
    public bool JustCompleted { get; private set; }

    public void Start()
    {
        _step = 0;
        _stepStarted = DateTime.UtcNow;
    }

    public void NotifyDrag()       { if (_step == 0 && PastMinDisplay()) Advance(); }
    public void NotifyRightClick() { if (_step == 1 && PastMinDisplay()) Advance(); }

    private bool PastMinDisplay() => (DateTime.UtcNow - _stepStarted).TotalSeconds >= MinStepSeconds;

    public (string Text, int Step, int Total)? Tick()
    {
        if (!Active) return null;
        if ((DateTime.UtcNow - _stepStarted).TotalSeconds > StepSeconds) Advance();
        return Active ? (Steps[_step], _step, Steps.Length) : null;
    }

    public bool ConsumeJustCompleted()
    {
        if (!JustCompleted) return false;
        JustCompleted = false;
        return true;
    }

    private void Advance()
    {
        _step++;
        _stepStarted = DateTime.UtcNow;
        if (!Active) JustCompleted = true;
    }
}
