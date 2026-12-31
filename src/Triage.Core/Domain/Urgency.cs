using System.Text.Json.Serialization;

namespace Triage.Core.Domain;

/// <summary>
/// Clinical urgency, ordered so that a higher value is more urgent.
/// "Needs information" is a separate outcome, not a level of urgency.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<Urgency>))]
public enum Urgency
{
    Routine = 0,
    Urgent = 1,
    Emergency = 2,
}
