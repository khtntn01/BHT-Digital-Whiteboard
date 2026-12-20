using BHT.Core.Models;

namespace BHT.Presentation;

public sealed class PresentationRevealController
{
    public bool IsRevealModeActive { get; private set; }
    public int CurrentStep { get; private set; } = int.MaxValue;
    public int MaxSteps { get; private set; }

    public void StartStepByStepReveal(BoardPage page)
    {
        int order = 1;
        foreach (var el in page.Elements)
            el.RevealOrder = order++;
        foreach (var st in page.Strokes)
            st.RevealOrder = order++;

        MaxSteps = order - 1;
        CurrentStep = MaxSteps > 0 ? 1 : 0;
        IsRevealModeActive = true;
    }

    public int NextStep()
    {
        if (!IsRevealModeActive) return int.MaxValue;
        if (CurrentStep < MaxSteps) CurrentStep++;
        return CurrentStep;
    }

    public int PreviousStep()
    {
        if (!IsRevealModeActive) return int.MaxValue;
        if (CurrentStep > 0) CurrentStep--;
        return CurrentStep;
    }

    public void ExitRevealMode(BoardPage page)
    {
        IsRevealModeActive = false;
        CurrentStep = int.MaxValue;
        foreach (var el in page.Elements) el.RevealOrder = 0;
        foreach (var st in page.Strokes) st.RevealOrder = 0;
    }
}
