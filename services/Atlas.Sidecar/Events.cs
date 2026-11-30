using PKForge.Domain;
using PKForge.Engine;

namespace Atlas.Sidecar;

/// <summary>
/// Event Center: discontinued key-item events, reached by playing the game. The flags and items are PKForge's
/// <see cref="KeyItemEventService"/>; Atlas offers only the entries below, writes only its managed copy, backs it
/// up first and records every activation. It creates no Pokémon and accepts no flag, item or value from a caller.
/// </summary>
public sealed partial class AtlasHost
{
    /// <summary>What history says about an event. Anything PKForge lists that is not here is not offered.</summary>
    private sealed record EventFacts(bool Distributed, string History, string Unlocks);

    private const string EonGba = "An official Eon Ticket distribution. The original method and regions varied.";
    private const string Aurora = "Officially given out at Nintendo events and promotions. Availability varied by region.";
    private const string Mythical = "Officially distributed by Wi-Fi or at events. Availability varied by region.";
    private const string Flute = "Never officially distributed. This content was left unreleased.";

    private static readonly Dictionary<string, EventFacts> KnownEvents = new()
    {
        ["rs-eon"] = new(true, EonGba, "A ferry to Southern Island, where Latias or Latios waits."),
        ["e-eon"] = new(true, EonGba, "A ferry to Southern Island, where Latias or Latios waits."),
        ["e-aurora"] = new(true, Aurora, "A ferry to Birth Island, where Deoxys waits."),
        ["e-oldseamap"] = new(true, "Originally distributed in Japan only.", "A voyage to Faraway Island, where Mew waits."),
        ["e-mystic"] = new(true, Aurora, "A ferry to Navel Rock, where Lugia and Ho-Oh wait."),
        ["frlg-aurora"] = new(true, Aurora, "A ferry to Birth Island, where Deoxys waits."),
        ["frlg-mystic"] = new(true, Aurora, "A ferry to Navel Rock, where Lugia and Ho-Oh wait."),
        ["dp-member"] = new(true, Mythical, "The way to Newmoon Island and Darkrai."),
        ["dp-oak"] = new(true, Mythical, "The way to Flower Paradise and Shaymin."),
        ["dp-azure"] = new(false, Flute, "The way to the Hall of Origin and Arceus."),
        ["pt-member"] = new(true, Mythical, "The way to Newmoon Island and Darkrai."),
        ["pt-oak"] = new(true, Mythical, "The way to Flower Paradise and Shaymin."),
        ["pt-azure"] = new(false, Flute, "The way to the Hall of Origin and Arceus."),
        ["pt-secret"] = new(true, Mythical, "Rotom’s Room, where Rotom can change form."),
        ["hgss-enigma"] = new(true, Mythical, "Latias or Latios in Pewter City."),
        ["bw-liberty"] = new(true, Mythical, "A boat to Liberty Garden and Victini."),
        ["oras-eon"] = new(true, "Officially distributed through StreetPass and promotions.", "Southern Island, where Latias or Latios waits."),
        ["c-gsball"] = new(true, "Originally distributed in Japan through the Mobile Adapter, and later built into the Virtual Console release.",
            "The GS Ball and the Ilex Forest shrine, where Celebi waits."),
    };

    private static string EventTitle(string id) => id switch
    {
        "c-gsball" => "GS Ball",
        "hgss-enigma" => "Enigma Stone",
        "bw-liberty" => "Liberty Pass",
        "pt-secret" => "Secret Key",
        _ when id.EndsWith("-eon") => "Eon Ticket",
        _ when id.EndsWith("-aurora") => "Aurora Ticket",
        _ when id.EndsWith("-mystic") => "Mystic Ticket",
        _ when id.EndsWith("-oldseamap") => "Old Sea Map",
        _ when id.EndsWith("-member") => "Member Card",
        _ when id.EndsWith("-oak") => "Oak’s Letter",
        _ when id.EndsWith("-azure") => "Azure Flute",
        _ => "An event",
    };

    private IEnumerable<Operation> Activations(string saveId) =>
        Journal().Where(o => o.Kind == "event" && o.SaveId == saveId && o.Status == "committed").OrderByDescending(o => o.At);

    /// <summary>Why this event cannot be activated in this save, or null when it can.</summary>
    private static string? EventRefusal(KeyItemEventStatus status, EventFacts facts, bool activatedBefore)
    {
        if (!facts.Distributed) return "Unreleased content is listed for the record and cannot be activated.";
        return status.State switch
        {
            KeyItemEventState.Completed => "This save has already completed this event.",
            KeyItemEventState.Used => "The ticket has already been used in this save.",
            KeyItemEventState.Enabled => "This save already has this event.",
            KeyItemEventState.Partial => "This save already holds part of this event. Atlas leaves it as it is.",
            _ when activatedBefore => "Atlas has already activated this event in this save once.",
            _ => null,
        };
    }

    /// <summary>The save's events and what Atlas has activated in it. Reads only.</summary>
    public object Events(string saveId)
    {
        var (bytes, sha) = Current(saveId);
        var save = Find(saveId);
        using var session = engine.OpenSession(bytes, save.Filename);
        var blocked = writer.WhyWritesAreRefused(saveId, session.Snapshot)
            ?? (ReadSession(save.Id) is not null ? "This save is in use by a game. Finish its session first." : null)
            ?? (Journal().Any(o => o.Status == "conflict") ? "An earlier operation needs attention. Changes are paused." : null);
        var done = Activations(saveId).ToList();
        var events = KeyItemEventService.GetEvents(session).Where(e => KnownEvents.ContainsKey(e.Id)).Select(e =>
        {
            var facts = KnownEvents[e.Id];
            return new
            {
                e.Id, title = EventTitle(e.Id), e.Destination, facts.Unlocks, facts.History, facts.Distributed, e.NeedsItem,
                state = e.State.ToString(), e.Prerequisite,
                refusal = blocked ?? EventRefusal(e, facts, done.Any(o => o.Event == e.Id)),
            };
        }).ToList();
        return new
        {
            saveId, hash = sha, events,
            history = done.Select(o => new { id = o.Id, eventId = o.Event, title = EventTitle(o.Event ?? ""), at = o.At }).ToList(),
        };
    }

    public async Task<object> ActivateEventAsync(string operationId, string saveId, string eventId, string expectedHash)
    {
        if (!Guid.TryParse(operationId, out _)) throw new InvalidOperationException("A reviewed operation ID is required.");
        if (Journal().FirstOrDefault(o => o.Id == operationId) is { } previous)
            return previous is { Kind: "event", Status: "committed" } && previous.SaveId == saveId && previous.Event == eventId && previous.BeforeSha256 == expectedHash
                ? State()
                : throw new InvalidOperationException("This operation did not commit. Review again.");
        RequireNoConflict();
        RequireNotPlaying(saveId);
        var save = Find(saveId);
        using var session = Open(saveId, expectedHash, out var bytes);
        var before = session.Snapshot;
        if (writer.WhyWritesAreRefused(saveId, before) is { } readOnly) throw new InvalidOperationException(readOnly);
        var status = KeyItemEventService.GetEvents(session).FirstOrDefault(e => e.Id == eventId);
        if (status is null || !KnownEvents.TryGetValue(eventId, out var facts))
            throw new InvalidOperationException("That event is not available for this game.");
        if (EventRefusal(status, facts, Activations(saveId).Any(o => o.Event == eventId)) is { } refusal)
            throw new InvalidOperationException(refusal);

        var outcome = KeyItemEventService.Enable(session, eventId);
        if (!outcome.Success) throw new InvalidOperationException(outcome.Message);
        var candidate = session.Serialize().ToArray();
        // Reopen what would be written: the event must read as ready and every Pokémon must be untouched.
        using (var check = engine.OpenSession(candidate, save.Filename))
            if (KeyItemEventService.GetEvents(check).FirstOrDefault(e => e.Id == eventId)?.State != KeyItemEventState.Enabled ||
                !RecordHashes(candidate, save.Filename).SequenceEqual(RecordHashes(bytes, save.Filename)))
                throw new InvalidOperationException("The changed save did not verify. Nothing was written.");

        var operation = new Operation(operationId, "event", "prepared", saveId, -1, -1, expectedHash, Hash.Of(candidate),
            "", null, null, -1, -1, DateTimeOffset.UtcNow, Event: eventId);
        Record(operation);
        try
        {
            // PKForge's whole-file path: validate, back up the current copy, write atomically.
            await writer.WriteScopedAsync(saveId, before, candidate, WriteScope.Everything, "Before event");
        }
        catch
        {
            if (Current(saveId).Sha256 == expectedHash) Record(operation with { Status = "aborted" });
            throw;
        }
        Record(operation with { Status = "committed" });
        return State();
    }

    /// <summary>Every boxed and party record, byte for byte.</summary>
    private IEnumerable<(int Box, string Sha256)> RecordHashes(byte[] bytes, string filename) =>
        Records(bytes, filename).Select(r => (r.Box, r.Print.Sha256));
}
