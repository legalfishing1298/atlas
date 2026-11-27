using System.Security.Cryptography;
using PKHeX.Core;

namespace Atlas.Sidecar;

public record BoxedPokemon(int Slot, int Species, string SpeciesName, string Nickname, int Level, int Form, bool Shiny, int Gender, bool IsEgg, bool ChecksumValid);
public record NativeBox(int Index, string Name, List<BoxedPokemon> Pokemon);
public record SaveReview(string Game, string GameName, string Platform, string Format, string VersionCode, string SupportState, string Evidence, string Limitations, int Generation, string Context, string Language, int MaxSpecies, int NativeCapacity, int? PokedexSeen, int? PokedexCaught, string Trainer, int TrainerId, int SecretId, string PlayTime, int Boxed, int BoxCount, int SlotsPerBox, string Hash, int ByteLength, List<NativeBox> Boxes, int InvalidRecords);

public static class SaveReader
{
    public static SaveFile OpenManagedCopy(byte[] original)
    {
        // Reuse the complete read gate before permitting an in-database working
        // copy to be changed. The caller still has to validate the serialized
        // result with Read before committing it.
        var review = Read(original);
        if (review.Format != nameof(SAV3E) || review.Game != "emerald")
            throw new InvalidOperationException("Managed-copy deposits for this format are not verified. Read-only inspection remains available; only Emerald has deposit fixture coverage.");
        return SaveUtil.GetSaveFile(original.ToArray().AsMemory())
            ?? throw new InvalidOperationException("The managed save copy could not be decoded safely.");
    }

    // Decodes a private copy. Never normalizes, repairs, serializes, or reads party slots.
    public static SaveReview Read(byte[] original)
    {
        if (original.Length is < 512 or > 16_777_216)
            throw new InvalidOperationException("Choose one native save no larger than 16 MiB. Individual Pokémon files are not supported.");
        if (original[0] == 0x50 && original[1] == 0x4b)
            throw new InvalidOperationException("Archives are not native saves. Choose one extracted native save.");
        if (original.All(value => value == 0xFF))
            throw new InvalidOperationException("This is an erased or uninitialized save image (every byte is FF). Start the game, create an in-game save, close the game, then import the resulting native save. Nothing was imported.");
        if (original.All(value => value == 0x00))
            throw new InvalidOperationException("This is an empty or uninitialized save image (every byte is 00). Start the game, create an in-game save, close the game, then import the resulting native save. Nothing was imported.");
        var hash = Convert.ToHexStringLower(SHA256.HashData(original));
        SaveFile? save;
        try { save = SaveUtil.GetSaveFile(original.ToArray().AsMemory()); }
        catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or InvalidOperationException)
        { throw new InvalidOperationException("This file could not be decoded safely. It may be corrupt or unsupported."); }
        if (save is null) throw new InvalidOperationException("Unsupported or unrecognized native save. Nothing was imported.");
        var game = GameCompatibilityRegistry.Resolve(save);
        if (!save.IsVersionValid()) throw new InvalidOperationException("The decoded save's internal game version does not match its format. Nothing was imported.");
        if (!save.ChecksumsValid) throw new InvalidOperationException("Save checksum validation failed. Choose a known-good backup; Atlas will not repair or change the original.");
        if (!save.HasBox || save.BoxCount is < 1 or > 64 || save.BoxSlotCount is < 1 or > 1000 || save.BoxCount * save.BoxSlotCount > 2000)
            throw new InvalidOperationException("This save has no bounded box layout that Atlas can inspect safely.");
        var names = GameInfo.GetStrings("en").Species;
        var boxes = new List<NativeBox>();
        var invalid = 0;
        for (var b = 0; b < save.BoxCount; b++)
        {
            var records = new List<BoxedPokemon>();
            for (var s = 0; s < save.BoxSlotCount; s++)
            {
                var pk = save.GetBoxSlotAtIndex(b, s);
                if (pk.Species == 0) continue;
                var valid = pk.ChecksumValid && pk.Species <= save.MaxSpeciesID;
                if (!valid) invalid++;
                // Do not derive level or text from a corrupt record.
                records.Add(new(s, pk.Species, valid && pk.Species < names.Count ? names[pk.Species] : "Unrecognized record",
                    valid ? pk.Nickname : "", valid ? pk.CurrentLevel : 0, pk.Form, pk.IsShiny, pk.Gender, pk.IsEgg, valid));
            }
            boxes.Add(new(b, save is IBoxDetailName named ? named.GetBoxName(b) : $"Box {b + 1}", records));
        }
        int? seen = null, caught = null;
        if (save.HasPokeDex)
        {
            try { seen = save.SeenCount; caught = save.CaughtCount; }
            catch (Exception) { /* Optional progress metadata must never weaken boxed-data preservation. */ }
        }
        var language = save.Language is >= byte.MinValue and <= byte.MaxValue && Enum.IsDefined(typeof(LanguageID), (byte)save.Language)
            ? ((LanguageID)(byte)save.Language).ToString() : "Unknown";
        return new(game.Id, game.Name, game.Platform, game.Format, save.Version.ToString(), game.SupportState, game.Evidence, game.Limitations,
            save.Generation, save.Context.ToString(), language, save.MaxSpeciesID, save.SlotCount, seen, caught, save.OT, save.TID16, save.SID16, save.PlayTimeString,
            boxes.Sum(b => b.Pokemon.Count), save.BoxCount, save.BoxSlotCount, hash, original.Length, boxes, invalid);
    }
}
