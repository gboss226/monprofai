using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MonProfAI.Application.UseCases.CoursePlans;

/// <summary>What the student came to do.</summary>
public enum StudentIntent
{
    /// <summary>« salut », « je sais pas » : no plan, Paul chats and offers ideas.</summary>
    None,
    /// <summary>« je veux travailler les nombres complexes » : learn a notion.</summary>
    Notion,
    /// <summary>A statement typed or a photo of an exercise: solve it.</summary>
    Exercise,
    /// <summary>« donne-moi des exos » : a series of exercises.</summary>
    Practice,
    /// <summary>« j'ai un DS jeudi sur les dérivées » : prepare a test.</summary>
    Revision,
    /// <summary>« c'est quoi un conjugué ? » : no plan, an answer and an example.</summary>
    Question,
}

/// <param name="Sure">False when the message could mean several things: Paul asks one short question.</param>
/// <param name="Topic">What the student named, in his words (« les dérivées »), to look the notion up.</param>
/// <param name="When">For a revision, when the test is (« jeudi »).</param>
/// <param name="ChangesSubject">The student says he wants something else (« plutôt », « autre chose »).</param>
public sealed record DetectedIntent(StudentIntent Intent, bool Sure, string? Topic = null, string? When = null, bool ChangesSubject = false)
{
    public string Name => IntentDetector.Name(Intent);
}

/// <summary>
/// Classifies what the student asks, from French cues, without calling the model: cheap, predictable and tested.
/// The result is a hint for the tutor, who has the last word (he creates the plan) and asks one short question when
/// the hint is not sure.
/// </summary>
public static class IntentDetector
{
    private const RegexOptions Options = RegexOptions.CultureInvariant;

    private static readonly Regex Greeting = new(
        @"^(salut|bonjour|bonsoir|coucou|hello|hey|yo|wesh|re|cc|slt|bjr)( (paul|prof|monsieur|toi|a toi|ca va|comment ca va|tout le monde))*[ !.?]*$", Options);
    private static readonly Regex Undecided = new(
        @"^(je (ne )?sais pas|jsp|j'?sais pas|aucune idee|n'?importe|comme tu veux|ce que tu veux|rien|pas d'?idee|je sais pas trop|choisis|a toi de voir|tu choisis)\b", Options);

    private static readonly Regex Test = new(
        @"\b(ds|devoir surveille|devoir sur table|controle|interro|interrogation|examen|exam|bac|brevet|partiel|evaluation|eval|epreuve)\b", Options);
    private static readonly Regex Revise = new(@"\b(reviser|revision|revisions|je revise|preparer)\b", Options);

    private static readonly Regex Practice = new(
        @"\b((donne|propose|file|envoie|balance|fais)[- ]?(moi|nous)\b.*\b(exos?|exercices?|entrainement)|m'?entrainer|s'?entrainer|entrainement|serie d'?exercices|des exos|plein d'?exos|plus d'?exos|d'?autres exos|enchainer des)", Options);

    private static readonly Regex ExerciseWords = new(
        @"\b(j'?ai un (exo|exercice|probleme|dm)|mon (exo|exercice|dm)|cet (exo|exercice)|un exo (a faire|que)|je bloque sur (un|mon|cet) (exo|exercice)|aide[- ]moi (a|pour) (resoudre|faire|calculer)|exercice ?:|enonce ?:)", Options);
    private static readonly Regex StatementVerbs = new(
        @"\b(calculer|calcule|resoudre|resous|montrer que|montre que|demontrer|demontre|determiner|determine|soit|on considere|on pose|simplifier|developper|factoriser|deriver|etudier les variations|justifier)\b", Options);
    private static readonly Regex MathSigns = new(@"(\$|\\frac|\\sqrt|[a-z]\([a-z0-9]\)|\^|=|[0-9]\s*[+\-*/×÷]\s*[0-9a-z(]|\b[xyz]\s*[+\-=])", Options);

    private static readonly Regex QuestionStart = new(
        @"^(c'?est quoi|c ?quoi|qu'?est[- ]ce (que|qu'?)|qu'?est ce|pourquoi|comment (on|est[- ]ce|ca|faire|calculer|trouver|reconnaitre|savoir)|ca veut dire|que veut dire|a quoi sert|quelle est la difference|quelle difference|est[- ]ce que|c'?est vrai que|peux[- ]tu m'?expliquer ce qu'?est|explique[- ]moi ce qu'?est|definition de|def de)", Options);

    private static readonly Regex Learn = new(
        @"\b(je (veux|voudrais|souhaite|vais|dois|aimerais)|j'?aimerais|on (peut|pourrait|va)|on fait|faire|tu peux)? ?(travailler|bosser|apprendre|comprendre|voir|revoir|reprendre|attaquer|etudier|commencer|m'?expliquer|explique[- ]moi|apprends[- ]moi)\b", Options);

    private static readonly Regex Change = new(
        @"\b(plutot|autre chose|changer de (sujet|notion|chapitre|theme)|on change|on passe a|passons a|finalement|laisse tomber|a la place|maintenant je (veux|voudrais|prefere)|on peut faire autre)\b", Options);

    private static readonly Regex TopicAfter = new(
        @"\b(?:sur|travailler|bosser|apprendre|comprendre|revoir|reviser|reprendre|etudier|voir|attaquer|expliquer|explique[- ]moi|apprends[- ]moi|exos? de|exercices? de|exercices? sur|chapitre)\s+(?:sur\s+)?(?:(?:les|la|le|l'|des|du|de la|de l'|un|une)\s*)?(.+?)(?:[.!?,;]|\bpour\b|\bavant\b|\bjeudi\b|\blundi\b|\bmardi\b|\bmercredi\b|\bvendredi\b|\bsamedi\b|\bdimanche\b|\bdemain\b|\bla semaine\b|$)", Options);

    private static readonly Regex Day = new(
        @"\b(demain|apres[- ]demain|lundi|mardi|mercredi|jeudi|vendredi|samedi|dimanche|ce week[- ]end|la semaine prochaine|dans \d+ jours?|le \d{1,2}( \w+)?)\b", Options);

    public static DetectedIntent Detect(string? message, bool hasImage = false)
    {
        var text = Normalize(message ?? "");
        var changes = Change.IsMatch(text);

        if (text.Length == 0)
            return hasImage ? new(StudentIntent.Exercise, true) : new(StudentIntent.None, true);
        if (Greeting.IsMatch(text) || Undecided.IsMatch(text))
            return new(StudentIntent.None, true, ChangesSubject: changes);

        var topic = Topic(text);

        if (Test.IsMatch(text) || (Revise.IsMatch(text) && !Practice.IsMatch(text)))
            return new(StudentIntent.Revision, true, topic, Day.Match(text) is { Success: true } d ? d.Value : null, changes);

        if (Practice.IsMatch(text))
            return new(StudentIntent.Practice, true, topic, ChangesSubject: changes);

        var looksLikeStatement = StatementVerbs.IsMatch(text) && MathSigns.IsMatch(text);
        if (hasImage || ExerciseWords.IsMatch(text) || looksLikeStatement || (MathSigns.IsMatch(text) && text.Length > 40 && !QuestionStart.IsMatch(text)))
            return new(StudentIntent.Exercise, true, ChangesSubject: changes);

        if (QuestionStart.IsMatch(text))
            return new(StudentIntent.Question, true, topic, ChangesSubject: changes);

        // « on peut revoir les complexes ? » asks to learn, not a question to answer.
        if (Learn.IsMatch(text) && topic is not null)
            return new(StudentIntent.Notion, true, topic, ChangesSubject: changes);

        if (text.EndsWith('?'))
            return new(StudentIntent.Question, true, topic, ChangesSubject: changes);

        // A few words that name something (« les dérivées ») : probably a notion, but Paul checks.
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        if (words is >= 1 and <= 6)
            return new(StudentIntent.Notion, false, topic ?? message!.Trim(), ChangesSubject: changes);

        return new(StudentIntent.None, false, topic, ChangesSubject: changes);
    }

    public static string Name(StudentIntent intent) => intent switch
    {
        StudentIntent.None => "aucune",
        StudentIntent.Notion => "notion",
        StudentIntent.Exercise => "exercice",
        StudentIntent.Practice => "entrainement",
        StudentIntent.Revision => "revision",
        StudentIntent.Question => "question",
        _ => throw new ArgumentOutOfRangeException(nameof(intent)),
    };

    /// <summary>One line for the tutor's prompt.</summary>
    public static string Describe(DetectedIntent detected)
    {
        var sb = new StringBuilder($"Intention probable du dernier message de l'élève : **{detected.Name}**");
        if (detected.Topic is { } topic)
            sb.Append($", sujet « {topic} »");
        if (detected.When is { } when)
            sb.Append($", échéance « {when} »");
        sb.Append(detected.Sure ? "." : " (pas sûr : pose-lui UNE question courte pour préciser, sans deviner).");
        if (detected.ChangesSubject)
            sb.Append(" Il semble vouloir changer de sujet : s'il le confirme, utilise remplacer_plan.");
        return sb.ToString();
    }

    /// <summary>Lower case, without accents, typographic apostrophes and extra spaces.</summary>
    public static string Normalize(string text)
    {
        var decomposed = text.Trim().ToLowerInvariant().Replace('’', '\'').Replace('`', '\'').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ");
    }

    private static string? Topic(string normalized)
    {
        var match = TopicAfter.Match(normalized);
        if (!match.Success)
            return null;
        var topic = match.Groups[1].Value.Trim(' ', '\'', '"', '«', '»');
        if (topic.Length is < 3 or > 80 || topic is "ca" or "quoi" or "un truc" or "des trucs")
            return null;
        return topic;
    }
}
