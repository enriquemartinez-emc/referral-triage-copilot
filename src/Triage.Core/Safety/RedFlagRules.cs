using System.Globalization;
using System.Text.RegularExpressions;
using Triage.Core.Letters;

namespace Triage.Core.Safety;

/// <param name="Guideline">The ID of the guideline the rule comes from.</param>
/// <param name="Rule">The emergency it describes.</param>
/// <param name="Evidence">The passages that matched, from the letter or the patient record.</param>
public sealed record RedFlag(string Guideline, string Rule, IReadOnlyList<string> Evidence);

/// <summary>
/// The emergencies in our fictional guidelines, checked in plain code. It matches wording, so it misses unusual
/// phrasing and sometimes fires without need. That is acceptable because a match can only raise urgency.
/// </summary>
public static class RedFlagRules
{
    private const string BackPain = "back-pain";
    private const string Bowel = "bowel-symptoms";
    private const string Breathing = "breathlessness";
    private const string Chest = "chest-pain";
    private const string Head = "headache";
    private const string Skin = "skin-lesions";

    // Findings. A dot never matches a line break here, because each sentence is put on one line first.
    private static readonly Finding ChestPain = Says(
        @"\bchest\s+(\w+\s+){0,2}(pains?|tightness|pressure|discomfort|ache|heaviness)\b",
        @"\b(pains?|tightness|pressure|discomfort|ache|heaviness)\b.{0,40}\bchest\b"
    );
    private static readonly Finding Breathless = Says(
        @"\bbreathless(ness)?\b",
        @"\bshort(ness)?\s+of\s+breath\b",
        @"\bdyspno?ea\b"
    );
    private static readonly Finding Faint = Says(
        @"\b(faint(s|ed|ing|ness)?|syncope|collapsed?|blacked\s+out|light-?headed(ness)?)\b"
    );
    private static readonly Finding Fever = Says(@"\b(fever(ish|s)?|febrile|pyrexial?)\b");
    private static readonly Finding Headache = Says(@"\bheadaches?\b");
    private static readonly Finding BackPains = Says(
        @"\bback\b.{0,30}\bpain",
        @"\bpain\b.{0,30}\bback\b",
        @"\bsciatica\b"
    );
    private static readonly Finding BlackStools = Says(
        @"\b(black|tarry)\b.{0,20}\b(stools?|motions?|faeces|poos?)\b",
        @"\b(stools?|motions?|faeces|poos?)\b.{0,40}\b(black|tarry)\b",
        @"\bmela?ena\b"
    );
    private static readonly Finding HeavyBleeding = Says(
        @"\b(heavy|heavily|profuse|large)\b.{0,30}\b(rectal|rectum|back\s+passage)\b",
        @"\b(rectal|rectum|back\s+passage)\b.{0,30}\b(heavy|heavily|profuse)\b"
    );

    /// <summary>
    /// The guideline says "fast" and "low" without numbers. These limits are our choice for the demo.
    /// </summary>
    private static readonly Finding Unstable = Any(
        Faint,
        Reads(@"\b(pulse|heart\s+rate|HR)\D{0,12}(?<value>\d{2,3})\b", value => value > 100),
        Reads(@"\b(blood\s+pressure|BP)\D{0,12}(?<value>\d{2,3})\s*/", systolic => systolic < 100)
    );
    private static readonly Finding Anticoagulant = Says(
        @"\b(anticoagula\w+|blood\s+thinners?|warfarin|apixaban|rivaroxaban|edoxaban|dabigatran|heparin|enoxaparin|dalteparin|tinzaparin)\b"
    );

    private static readonly Rule[] Rules =
    [
        new(
            Chest,
            "Chest pain at rest, lasting more than 15 minutes, or with sweating, breathlessness or fainting",
            ChestPain,
            Any(
                Says(@"(?<!\b(comfortable|well|fine|free|settles|nothing|not)\s+)\bat\s+rest\b"),
                Says(
                    @"\b(last(s|ed|ing)?|for)\s+(\w+\s+){0,3}((1[6-9]|[2-9]\d|\d{3,})\s*min|(\d+|an?|one|two|three|four|several|many)\s+hours?|half\s+an\s+hour|(twenty|thirty|forty|fifty|sixty)\s+min)"
                ),
                Says(@"\b(sweat(s|y|ing)?|clammy)\b"),
                Breathless,
                Faint
            )
        ),
        new(
            Chest,
            "Chest pain that is still present today",
            ChestPain,
            Says(
                @"\b(still|ongoing|persist\w*|continu\w*)\b.{0,30}\b(pains?|tightness|pressure|discomfort|ache|heaviness)\b",
                @"\b(pains?|tightness|pressure|discomfort|ache|heaviness)\b.{0,30}\b(ongoing|persists|continues|still\s+there|still\s+present|today|this\s+morning)\b"
            )
        ),
        new(
            Head,
            "Sudden severe headache reaching its worst within five minutes",
            Headache,
            Any(
                Says(@"\bthunderclap\b"),
                All(
                    Says(@"\b(sudden(ly)?|abrupt(ly)?|out\s+of\s+nowhere)\b"),
                    Says(
                        @"\b(worst|peak(ed)?|maxim\w+)\b.{0,40}\b(seconds?|minutes?|instantly|immediately|at\s+once)\b",
                        @"\b(seconds?|minutes?|instantly|immediately)\b.{0,40}\b(worst|peak|maxim\w+)\b",
                        @"\bworst\s+(headache|pain)\b"
                    )
                )
            )
        ),
        new(
            Head,
            "Headache with fever, neck stiffness, confusion or new weakness",
            Headache,
            Any(
                Fever,
                Says(@"\bneck\b.{0,20}\bstiff", @"\bstiff(ness)?\b.{0,20}\bneck\b"),
                Says(@"\b(confus(ed|ion)|disorient(ed|ation)|drows(y|iness))\b"),
                Says(@"\bweak(ness)?\b")
            )
        ),
        new(
            BackPain,
            "Numbness in the saddle area",
            Says(
                @"\b(numb(ness)?|loss\s+of\s+(feeling|sensation))\b.{0,30}\b(saddle|perine(um|al)|genitals?|groin)\b",
                @"\b(saddle|perine(um|al)|genitals?|groin)\b.{0,30}\b(numb(ness)?|ana?esthesia)\b"
            )
        ),
        new(
            BackPain,
            "New difficulty passing urine or loss of bowel control",
            BackPains,
            Says(
                @"\b(not|unable|cannot|can't|couldn't|difficulty|trouble|struggl\w+)\b.{0,25}\b(pass(ing)?\s+(any\s+)?(urine|water)|urinat\w+)\b",
                @"\burinary\s+retention\b",
                @"\b(faecal|fecal|bowel|doubly)\s+incontinen(ce|t)\b",
                @"\b(loss\s+of|lost)\s+(\w+\s+){0,3}bowels?\b"
            )
        ),
        new(
            BackPain,
            "Weakness in both legs",
            BackPains,
            Says(
                @"\b(both|bilateral)\b.{0,30}\bweak(ness)?\b",
                @"\bweak(ness)?\b.{0,30}\b(both|bilateral(ly)?)\b"
            )
        ),
        new(
            Bowel,
            "Black stools or heavy rectal bleeding with a fast pulse, low blood pressure or faintness",
            Any(BlackStools, HeavyBleeding),
            Unstable
        ),
        new(
            Breathing,
            "Oxygen saturation below 92% on air",
            Reads(@"\b(saturations?|sats?|SpO2|SaO2)\b.{0,15}?\b(?<value>\d{2,3})\b", value =>
                value < 92
            )
        ),
        new(
            Breathing,
            "Breathlessness at rest",
            Says(@"\b(breathless(ness)?|short(ness)?\s+of\s+breath)\b.{0,20}\bat\s+rest\b")
        ),
        new(
            Breathing,
            "Sudden breathlessness with chest pain, a swollen calf or recent long travel",
            Says(
                @"\b(sudden(ly)?|abrupt(ly)?)\b.{0,30}\b(breathless(ness)?|short(ness)?\s+of\s+breath)\b",
                @"\b(breathless(ness)?|short(ness)?\s+of\s+breath)\b.{0,30}\b(sudden(ly)?|abrupt(ly)?)\b"
            ),
            Any(
                ChestPain,
                Says(
                    @"\bcalf\b.{0,30}\bsw(ollen|elling)\b",
                    @"\bsw(ollen|elling)\b.{0,30}\b(calf|calves)\b"
                ),
                Says(@"\b(flights?|flew|long-?\s?haul|long\s+(journey|drive|trip|travel))\b")
            )
        ),
        new(
            Skin,
            "Rapidly spreading painful skin redness in a person who is unwell",
            Says(@"\b(red|redness|cellulitis|erythema)\b"),
            Says(
                @"\b(rapid(ly)?|quick(ly)?|fast)\b.{0,30}\bspread(s|ing)?\b",
                @"\bspread(s|ing)?\b.{0,30}\b(rapidly|quickly|fast|hours)\b"
            ),
            Says(@"\b(pain(s|ful)?|tender|sore)\b"),
            Any(Fever, Says(@"\b(unwell|ill|shivering|rigors?|vomiting)\b"))
        ),
    ];

    /// <param name="record">The patient record, or null when it could not be read.</param>
    public static IReadOnlyList<RedFlag> Find(string letter, string? record)
    {
        var sentences = LetterText.Sentences(letter);
        var flags = new List<RedFlag>();
        foreach (var rule in Rules)
        {
            if (All(rule.Findings)(sentences) is { } evidence)
            {
                flags.Add(new RedFlag(rule.Guideline, rule.Text, Tidy(evidence)));
            }
        }

        if (BlackStools(sentences) is { } stools)
        {
            var recorded = record
                ?.Split('\n')
                .Where(line =>
                    !line.StartsWith("Allergies:", StringComparison.Ordinal)
                    && Anticoagulant([line]) is not null
                );
            string[] anticoagulants = [.. Anticoagulant(sentences) ?? [], .. recorded ?? []];
            if (anticoagulants.Length > 0)
            {
                flags.Add(
                    new RedFlag(
                        Bowel,
                        "Black stools in a person taking an anticoagulant",
                        Tidy([.. stools, .. anticoagulants])
                    )
                );
            }
            else if (record is null)
            {
                // Unknown is not the same as safe.
                flags.Add(
                    new RedFlag(
                        Bowel,
                        "Black stools, and the medicine list could not be checked for an anticoagulant",
                        Tidy(stools)
                    )
                );
            }
        }

        return flags;
    }

    private static IReadOnlyList<string> Tidy(IEnumerable<string> evidence) =>
        [.. evidence.Distinct().Select(LetterText.Shorten)];

    /// <summary>Returns the sentences that show the finding, or null when it is absent.</summary>
    private delegate IReadOnlyList<string>? Finding(IReadOnlyList<string> sentences);

    private sealed record Rule(string Guideline, string Text, params Finding[] Findings);

    private static Finding Says(params string[] patterns)
    {
        var regexes = patterns.Select(Compile).ToArray();
        return sentences =>
            sentences.FirstOrDefault(s =>
                regexes.Any(r => r.Matches(s).Any(m => !Negation.Precedes(s, m.Index)))
            )
                is { } sentence
                ? [sentence]
                : null;
    }

    private static Finding Reads(string pattern, Func<int, bool> matters)
    {
        var regex = Compile(pattern);
        return sentences =>
            sentences.FirstOrDefault(s =>
                regex
                    .Matches(s)
                    .Any(m =>
                        matters(int.Parse(m.Groups["value"].Value, CultureInfo.InvariantCulture))
                    )
            )
                is { } sentence
                ? [sentence]
                : null;
    }

    private static Finding Any(params Finding[] findings) =>
        sentences => findings.Select(f => f(sentences)).FirstOrDefault(e => e is not null);

    private static Finding All(params Finding[] findings) =>
        sentences =>
        {
            var evidence = new List<string>();
            foreach (var finding in findings)
            {
                if (finding(sentences) is not { } found)
                {
                    return null;
                }

                evidence.AddRange(found);
            }

            return evidence;
        };

    /// <summary>The timeout stops a hostile letter from keeping the server busy.</summary>
    private static Regex Compile(string pattern) =>
        new(
            pattern,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1)
        );
}
