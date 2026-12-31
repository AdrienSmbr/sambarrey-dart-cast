namespace SambarreyDart.Domain.Training;

/// <summary>Ce que le test conseille de travailler.</summary>
public enum TrainingFocus
{
    Scoring,
    Doubles,
    Balanced,
}

public static class TrainingFocusExtensions
{
    public static string Label(this TrainingFocus focus) => focus switch
    {
        TrainingFocus.Scoring => "Travailler la marque",
        TrainingFocus.Doubles => "Travailler les doubles",
        TrainingFocus.Balanced => "Tout travailler",
        _ => throw new ArgumentOutOfRangeException(nameof(focus), focus, null),
    };

    public static string Advice(this TrainingFocus focus) => focus switch
    {
        TrainingFocus.Scoring =>
            "Vos doubles suivent, mais les points ne rentrent pas assez vite. " +
            "Entraînez-vous au 20 : viser toujours le même endroit est ce qui fait monter la moyenne.",
        TrainingFocus.Doubles =>
            "Vous marquez bien mais vous ne finissez pas. Bob's 27 est fait pour ça : " +
            "il met la pression sur les doubles comme une vraie fin de partie.",
        TrainingFocus.Balanced =>
            "Marque et doubles sont au même niveau. Alternez l'entraînement au 20 " +
            "et Autour de l'horloge pour progresser sans laisser un côté derrière.",
        _ => throw new ArgumentOutOfRangeException(nameof(focus), focus, null),
    };
}
