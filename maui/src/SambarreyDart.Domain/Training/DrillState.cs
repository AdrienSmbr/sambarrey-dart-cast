using System.Globalization;
using SambarreyDart.Domain.Entities;

namespace SambarreyDart.Domain.Training;

/// <summary>
/// L'état d'une séance en cours, règles de l'exercice comprises.
///
/// Tout est dérivé de la liste des fléchettes saisies : annuler une fléchette
/// revient à la retirer de la liste et à tout recalculer. C'est plus de calcul
/// que de maintenir des compteurs, mais sur quelques dizaines de fléchettes ça
/// ne se mesure pas, et ça supprime la classe de bugs où un compteur oublie
/// d'être décrémenté à l'annulation.
///
/// L'objet est modifiable et ne notifie rien : c'est à l'écran de relire ses
/// propriétés après chaque action (<see cref="RegisterThrow"/>, <see cref="Undo"/>…).
/// </summary>
public sealed class DrillState
{
    /// <summary>Fléchettes par volée.</summary>
    public const int DartsPerTurn = 3;

    /// <summary>Volées de marque du test, puis fléchettes sur les doubles.</summary>
    public const int SkillTestScoringRounds = 10;
    public const int SkillTestDoubleDarts = 20;

    public const int ScoringRounds = 10;
    public const int CheckoutRounds = 10;

    /// <summary>Le 20 : la cible de marque de référence, celle que tout le monde vise.</summary>
    public const int ScoringTarget = 20;

    /// <summary>Affiché à la place de la cible quand il n'en reste plus (tiret long de l'app Android).</summary>
    private const string NoTarget = "\u2014";

    /// <summary>
    /// Une fléchette saisie, gardée pour pouvoir revenir en arrière.
    ///
    /// On mémorise la fléchette et non l'état qui en découle : rejouer la liste
    /// depuis le début est toujours juste, alors qu'un empilement d'états devrait
    /// être maintenu en parallèle de chaque règle d'exercice, et divergerait au
    /// premier oubli.
    /// </summary>
    private readonly record struct DrillThrow(int BaseValue, int Multiplier)
    {
        public int Points => BaseValue * Multiplier;

        public string Label =>
            BaseValue == 0 ? "RATÉ"
            : BaseValue == 25 && Multiplier == 2 ? "BULL"
            : Multiplier == 1 ? Number(BaseValue)
            : (Multiplier == 2 ? "D" : "T") + Number(BaseValue);
    }

    private readonly Func<int> _nextCheckoutTarget;
    private readonly int _initialCheckout;
    private readonly List<DrillThrow> _throws = [];

    /// <summary>Volées jouées en entier, pour les exercices qui comptent en volées.</summary>
    private readonly int _roundsPlanned;

    /// <summary>Cible atteinte dans une progression (horloge, Bob's 27).</summary>
    private int _targetIndex;

    /// <summary>Fléchettes déjà lancées sur la cible en cours, pour Bob's 27 et l'horloge.</summary>
    private int _dartsOnTarget;

    /// <summary>Touches sur la cible en cours : Bob's 27 les compte, une par fléchette.</summary>
    private int _hitsOnTarget;

    private int _bobsScore = Bobs27.StartingScore;
    private bool _bobsBust;

    /// <summary>Score restant à finir, pour l'exercice de finitions.</summary>
    private int _checkoutTarget;
    private int _checkoutRemaining;
    private int _checkoutsDone;
    private int _checkoutsAttempted;

    /// <param name="kind">L'exercice joué.</param>
    /// <param name="nextCheckoutTarget">
    /// Le tirage des finitions, fourni de l'extérieur.
    ///
    /// Injecté plutôt qu'appelé en interne : un tirage au hasard caché dans l'état
    /// rend l'exercice de finitions impossible à vérifier autrement qu'au
    /// hasard, alors que c'est justement celui dont les règles (finir sur un
    /// double, dépassement) méritent d'être verrouillées.
    /// </param>
    public DrillState(TrainingKind kind, Func<int> nextCheckoutTarget)
    {
        ArgumentNullException.ThrowIfNull(nextCheckoutTarget);

        Kind = kind;
        _nextCheckoutTarget = nextCheckoutTarget;
        _initialCheckout = nextCheckoutTarget();
        _checkoutTarget = _initialCheckout;
        _checkoutRemaining = _initialCheckout;
        _roundsPlanned = kind switch
        {
            TrainingKind.SkillTest => SkillTestScoringRounds,
            TrainingKind.Scoring20 => ScoringRounds,
            _ => 0,
        };
    }

    /// <summary>
    /// L'état d'une séance telle que l'écran la lance : les finitions sont tirées
    /// au hasard parmi <see cref="CheckoutDrill.Checkouts"/>.
    /// </summary>
    public static DrillState CreateRandom(TrainingKind kind, Random? random = null)
    {
        var source = random ?? Random.Shared;
        return new DrillState(kind, () => CheckoutDrill.Checkouts[source.Next(CheckoutDrill.Checkouts.Count)]);
    }

    public TrainingKind Kind { get; }

    // --------------------------------------------------------------- LECTURE

    public int DartsThrown => _throws.Count;

    public int PointsScored => Kind switch
    {
        // Seule la manche de marque compte dans la moyenne du test : les
        // fléchettes sur les doubles ne mesurent pas la même chose et
        // écraseraient la moyenne vers le bas.
        TrainingKind.SkillTest => _throws.Take(ScoringPhaseDarts).Sum(dart => dart.Points),
        _ => _throws.Sum(dart => dart.Points),
    };

    /// <summary>
    /// Fléchettes sur lesquelles <see cref="PointsScored"/> a été marqué.
    ///
    /// Distinct de <see cref="DartsThrown"/> pour le seul test de niveau, dont la seconde
    /// manche vise les doubles et ne compte pas dans la marque. C'est CETTE
    /// valeur qu'il faut enregistrer en base à côté des points : les apparier
    /// avec le total des fléchettes divisait 600 points par 50 lancers et
    /// affichait 36 de moyenne pour un test réalisé à 60.
    /// </summary>
    public int ScoringDarts =>
        Kind == TrainingKind.SkillTest ? Math.Min(_throws.Count, ScoringPhaseDarts) : _throws.Count;

    public int Hits => Kind switch
    {
        TrainingKind.SkillTest => DoubleHits,
        TrainingKind.AroundTheClock => _targetIndex,
        TrainingKind.Bobs27 => BobsHits,
        TrainingKind.Checkout => _checkoutsDone,
        TrainingKind.Scoring20 => TwentiesHit,
        _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
    };

    public int Attempts => Kind switch
    {
        TrainingKind.SkillTest => Math.Min(DoubleDartsThrown, SkillTestDoubleDarts),
        TrainingKind.AroundTheClock => AroundTheClock.TargetCount,
        TrainingKind.Bobs27 => _targetIndex,
        TrainingKind.Checkout => _checkoutsAttempted,
        TrainingKind.Scoring20 => _throws.Count,
        _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
    };

    /// <summary>Le score enregistré en base, au sens de l'exercice.</summary>
    public int FinalScore => Kind switch
    {
        TrainingKind.AroundTheClock => DartsThrown,
        TrainingKind.Bobs27 => _bobsScore,
        TrainingKind.Checkout => _checkoutsDone,
        _ => PointsScored,
    };

    public double ThreeDartAverage => ScoringDarts > 0 ? PointsScored * 3.0 / ScoringDarts : 0.0;

    // ---- Phase du test de niveau

    /// <summary>Nombre de fléchettes de la manche de marque (volées prévues x 3).</summary>
    private int ScoringPhaseDarts => _roundsPlanned * DartsPerTurn;

    private bool IsDoublePhase => Kind == TrainingKind.SkillTest && _throws.Count >= ScoringPhaseDarts;

    private int DoubleDartsThrown => Math.Max(0, _throws.Count - ScoringPhaseDarts);

    private int DoubleHits => _throws.Skip(ScoringPhaseDarts).Count(dart => dart.Multiplier == 2);

    private int BobsHits => _throws.Count(dart => dart.Multiplier == 2);

    private int TwentiesHit => _throws.Count(dart => dart.BaseValue == ScoringTarget);

    // --------------------------------------------------------------- ÉCRITURE

    /// <summary>
    /// Enregistre une fléchette et fait avancer l'exercice.
    ///
    /// Le pavé rend toujours (valeur, multiplicateur) : c'est chaque exercice qui
    /// décide de ce que ça veut dire chez lui : un double touché, une cible
    /// passée, ou simplement des points.
    /// </summary>
    public void RegisterThrow(int baseValue, int multiplier)
    {
        if (IsFinished) return;
        _throws.Add(new DrillThrow(baseValue, multiplier));

        switch (Kind)
        {
            case TrainingKind.AroundTheClock:
                AdvanceClock(baseValue);
                break;
            case TrainingKind.Bobs27:
                AdvanceBobs(baseValue, multiplier);
                break;
            case TrainingKind.Checkout:
                AdvanceCheckout(baseValue, multiplier);
                break;
        }
    }

    /// <summary>Complète la volée en cours par des ratés, comme le bouton « merde » du jeu.</summary>
    public void RegisterMissedRest()
    {
        // Le nombre est lu une seule fois, avant de lancer : il change à chaque raté.
        var remaining = DartsRemainingInTurn;
        for (var dart = 0; dart < remaining; dart++) RegisterThrow(0, 1);
    }

    /// <summary>Annule la dernière fléchette en rejouant la séance sans elle.</summary>
    public void Undo()
    {
        if (_throws.Count == 0) return;
        var kept = _throws.Take(_throws.Count - 1).ToList();
        Reset();
        foreach (var dart in kept) RegisterThrow(dart.BaseValue, dart.Multiplier);
    }

    public void Reset()
    {
        _throws.Clear();
        _targetIndex = 0;
        _dartsOnTarget = 0;
        _hitsOnTarget = 0;
        _bobsScore = Bobs27.StartingScore;
        _bobsBust = false;
        _checkoutTarget = _initialCheckout;
        _checkoutRemaining = _initialCheckout;
        _checkoutsDone = 0;
        _checkoutsAttempted = 0;
    }

    private void AdvanceClock(int baseValue)
    {
        if (TargetAt(AroundTheClock.Targets, _targetIndex) is not { } target) return;
        if (baseValue == target)
        {
            _targetIndex++;
            _dartsOnTarget = 0;
        }
        else
        {
            _dartsOnTarget++;
        }
    }

    private void AdvanceBobs(int baseValue, int multiplier)
    {
        if (TargetAt(Bobs27.Targets, _targetIndex) is not { } target) return;
        // Le bull compte comme le double du 25 : c'est la règle du jeu.
        var isHit = baseValue == target && multiplier == 2;
        if (isHit) _hitsOnTarget++;
        _dartsOnTarget++;

        if (_dartsOnTarget < DartsPerTurn) return;

        _bobsScore = Bobs27.ScoreAfter(_bobsScore, target, _hitsOnTarget);
        _bobsBust = Bobs27.IsBust(_bobsScore);
        _targetIndex++;
        _dartsOnTarget = 0;
        _hitsOnTarget = 0;
    }

    private void AdvanceCheckout(int baseValue, int multiplier)
    {
        var points = baseValue * multiplier;
        // Une finition se termine sur un double, comme en partie : un score
        // ramené à zéro autrement est un dépassement, pas une finition.
        var finishes = points == _checkoutRemaining && multiplier == 2;
        var busts = points > _checkoutRemaining || (points == _checkoutRemaining && multiplier != 2);

        if (finishes)
        {
            _checkoutsDone++;
            _checkoutsAttempted++;
            _dartsOnTarget = 0;
            NextCheckout();
        }
        else if (busts)
        {
            _checkoutsAttempted++;
            _dartsOnTarget = 0;
            NextCheckout();
        }
        else
        {
            _checkoutRemaining -= points;
            _dartsOnTarget++;
            if (_dartsOnTarget >= DartsPerTurn)
            {
                _checkoutsAttempted++;
                _dartsOnTarget = 0;
                NextCheckout();
            }
        }
    }

    private void NextCheckout()
    {
        _checkoutTarget = _nextCheckoutTarget();
        _checkoutRemaining = _checkoutTarget;
    }

    // ------------------------------------------------------------- AFFICHAGE

    public int DartsRemainingInTurn
    {
        get
        {
            var remaining = Kind switch
            {
                TrainingKind.AroundTheClock => DartsPerTurn,
                TrainingKind.Bobs27 or TrainingKind.Checkout => DartsPerTurn - _dartsOnTarget,
                _ => DartsPerTurn - _throws.Count % DartsPerTurn,
            };
            return Math.Clamp(remaining, 1, DartsPerTurn);
        }
    }

    public string TargetLabel => Kind switch
    {
        TrainingKind.SkillTest => IsDoublePhase ? "DOUBLES" : "20",
        TrainingKind.Scoring20 => "20",
        TrainingKind.AroundTheClock => TargetAt(AroundTheClock.Targets, _targetIndex) is { } target
            ? (target == AroundTheClock.BullTarget ? "BULL" : Number(target))
            : NoTarget,
        TrainingKind.Bobs27 => TargetAt(Bobs27.Targets, _targetIndex) is { } target
            ? (target == Bobs27.BullTarget ? "BULL" : "D" + Number(target))
            : NoTarget,
        TrainingKind.Checkout => Number(_checkoutRemaining),
        _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
    };

    public string Instruction => Kind switch
    {
        TrainingKind.SkillTest => IsDoublePhase
            ? $"N'importe quel double. {Number(SkillTestDoubleDarts - DoubleDartsThrown)} fléchettes restantes."
            : $"Marquez le plus possible. Volée {Number(_throws.Count / DartsPerTurn + 1)} sur {Number(_roundsPlanned)}.",
        TrainingKind.Scoring20 =>
            $"Volée {Number(_throws.Count / DartsPerTurn + 1)} sur {Number(_roundsPlanned)}. Visez toujours le même endroit.",
        TrainingKind.AroundTheClock => "Simple, double ou triple : il suffit de toucher le chiffre.",
        TrainingKind.Bobs27 =>
            $"Le double uniquement. Rater les trois coûte {Number(TargetAt(Bobs27.Targets, _targetIndex) is { } target ? Bobs27.PointsFor(target) : 0)} points.",
        TrainingKind.Checkout => "À finir sur un double, en trois fléchettes.",
        _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
    };

    /// <summary>Avancement de la séance, entre 0 et 1.</summary>
    public double Progress
    {
        get
        {
            var progress = Kind switch
            {
                TrainingKind.SkillTest => (double)_throws.Count / (ScoringPhaseDarts + SkillTestDoubleDarts),
                TrainingKind.Scoring20 => (double)_throws.Count / ScoringPhaseDarts,
                TrainingKind.AroundTheClock => (double)_targetIndex / AroundTheClock.TargetCount,
                TrainingKind.Bobs27 => (double)_targetIndex / Bobs27.Targets.Count,
                TrainingKind.Checkout => (double)_checkoutsAttempted / CheckoutRounds,
                _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
            };
            return Math.Clamp(progress, 0.0, 1.0);
        }
    }

    /// <summary>Les fléchettes de la volée en cours, telles qu'affichées sous la cible.</summary>
    public IReadOnlyList<string> TurnDarts
    {
        get
        {
            var takenThisTurn = Kind switch
            {
                TrainingKind.Bobs27 or TrainingKind.Checkout => _dartsOnTarget,
                TrainingKind.AroundTheClock => 0,
                _ => _throws.Count % DartsPerTurn,
            };
            return _throws.Skip(_throws.Count - takenThisTurn).Select(dart => dart.Label).ToList();
        }
    }

    public IReadOnlyList<DrillStat> LiveStats => Kind switch
    {
        TrainingKind.SkillTest =>
        [
            new DrillStat("Moyenne / 3 fléchettes", FrenchNumber.Format(ThreeDartAverage, 1)),
            new DrillStat("Doubles touchés", $"{Number(DoubleHits)} / {Number(Math.Min(DoubleDartsThrown, SkillTestDoubleDarts))}"),
        ],
        TrainingKind.Scoring20 =>
        [
            new DrillStat("Moyenne / 3 fléchettes", FrenchNumber.Format(ThreeDartAverage, 1)),
            new DrillStat("Points", Number(PointsScored)),
            new DrillStat("20 touchés", $"{Number(TwentiesHit)} / {Number(_throws.Count)}"),
        ],
        TrainingKind.AroundTheClock =>
        [
            new DrillStat("Cibles passées", $"{Number(_targetIndex)} / {Number(AroundTheClock.TargetCount)}"),
            new DrillStat("Fléchettes", Number(DartsThrown)),
        ],
        TrainingKind.Bobs27 =>
        [
            new DrillStat("Score", Number(_bobsScore)),
            new DrillStat("Cible", $"{Number(_targetIndex + 1)} / {Number(Bobs27.Targets.Count)}"),
            new DrillStat("Doubles touchés", Number(BobsHits)),
        ],
        TrainingKind.Checkout =>
        [
            new DrillStat("Finitions réussies", $"{Number(_checkoutsDone)} / {Number(_checkoutsAttempted)}"),
            new DrillStat("Reste à faire", Number(CheckoutRounds - _checkoutsAttempted)),
        ],
        _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
    };

    public bool IsFinished => Kind switch
    {
        TrainingKind.SkillTest => _throws.Count >= ScoringPhaseDarts + SkillTestDoubleDarts,
        TrainingKind.Scoring20 => _throws.Count >= ScoringPhaseDarts,
        TrainingKind.AroundTheClock => _targetIndex >= AroundTheClock.TargetCount,
        // Bob's 27 s'arrête aussi quand le score tombe à zéro : c'est la règle.
        TrainingKind.Bobs27 => _bobsBust || _targetIndex >= Bobs27.Targets.Count,
        TrainingKind.Checkout => _checkoutsAttempted >= CheckoutRounds,
        _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
    };

    public string ResultHeadline => Kind switch
    {
        TrainingKind.SkillTest or TrainingKind.Scoring20 => FrenchNumber.Format(ThreeDartAverage, 1),
        TrainingKind.AroundTheClock => $"{Number(DartsThrown)} fléchettes",
        TrainingKind.Bobs27 => $"{Number(_bobsScore)} pts",
        TrainingKind.Checkout => $"{Number(_checkoutsDone)} / {Number(_checkoutsAttempted)}",
        _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
    };

    public string ResultDetail => Kind switch
    {
        TrainingKind.SkillTest =>
            $"Niveau {SkillLevels.Of(ThreeDartAverage).Label()} · {FrenchNumber.Format(DoubleHits * 100.0 / SkillTestDoubleDarts, 0)} % de doubles",
        TrainingKind.Scoring20 => $"Niveau {SkillLevels.Of(ThreeDartAverage).Label()}",
        TrainingKind.AroundTheClock => AroundTheClock.Rating(DartsThrown),
        TrainingKind.Bobs27 => _bobsBust ? "Tombé à zéro : la séance s'arrête là." : "Tour complet.",
        TrainingKind.Checkout => $"Finitions réussies sur {Number(CheckoutRounds)} tentatives.",
        _ => throw new InvalidOperationException($"Exercice inconnu : {Kind}"),
    };

    public IReadOnlyList<DrillStat> SummaryStats
    {
        get
        {
            var stats = new List<DrillStat> { new("Fléchettes lancées", Number(DartsThrown)) };
            switch (Kind)
            {
                case TrainingKind.SkillTest:
                    stats.Add(new DrillStat("Points marqués", Number(PointsScored)));
                    stats.Add(new DrillStat("Moyenne / fléchette", FrenchNumber.Format(ThreeDartAverage / 3, 1)));
                    stats.Add(new DrillStat("Doubles", $"{Number(DoubleHits)} / {Number(SkillTestDoubleDarts)}"));
                    break;

                case TrainingKind.Scoring20:
                    stats.Add(new DrillStat("Points marqués", Number(PointsScored)));
                    stats.Add(new DrillStat("20 touchés", $"{Number(TwentiesHit)} / {Number(_throws.Count)}"));
                    stats.Add(new DrillStat(
                        "Triples 20",
                        Number(_throws.Count(dart => dart.BaseValue == ScoringTarget && dart.Multiplier == 3))));
                    break;

                case TrainingKind.AroundTheClock:
                    stats.Add(new DrillStat("Cibles passées", $"{Number(_targetIndex)} / {Number(AroundTheClock.TargetCount)}"));
                    stats.Add(new DrillStat(
                        "Moyenne par cible",
                        FrenchNumber.Format(_targetIndex > 0 ? (double)DartsThrown / _targetIndex : 0.0, 1) + " fl."));
                    break;

                case TrainingKind.Bobs27:
                    stats.Add(new DrillStat("Cibles jouées", $"{Number(_targetIndex)} / {Number(Bobs27.Targets.Count)}"));
                    stats.Add(new DrillStat("Doubles touchés", Number(BobsHits)));
                    break;

                case TrainingKind.Checkout:
                    stats.Add(new DrillStat("Réussites", Number(_checkoutsDone)));
                    stats.Add(new DrillStat(
                        "Taux",
                        FrenchNumber.Format(_checkoutsAttempted > 0 ? _checkoutsDone * 100.0 / _checkoutsAttempted : 0.0, 0) + " %"));
                    break;
            }

            return stats;
        }
    }

    private static int? TargetAt(IReadOnlyList<int> targets, int index) =>
        index >= 0 && index < targets.Count ? targets[index] : null;

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
