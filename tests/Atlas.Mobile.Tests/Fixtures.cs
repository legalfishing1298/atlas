using System.Buffers.Binary;
using PKHeX.Core;

namespace Atlas.Mobile.Tests;

/// <summary>Disposable generated files only; never gameplay, legality or personal data.</summary>
public static class Fixtures
{
    /// <summary>Synthetic Emerald sector layout (same as tests/Atlas.Sidecar.Tests), optionally with one generated Eevee in box 1.</summary>
    public static byte[] Emerald(bool withEevee)
    {
        var data = new byte[0x20000];
        for (var group = 0; group < 2; group++)
            for (var sector = 0; sector < 14; sector++)
            {
                var offset = group * 0xE000 + sector * 0x1000;
                BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(offset + 0xFF4), (ushort)sector);
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset + 0xFF8), 0x08012025);
            }
        data[6] = data[7] = 0xff;
        var save = new SAV3E(data.AsMemory());
        save.Small[0xAC] = 2;
        save.Small[0x890] = 1;
        if (withEevee)
        {
            var pk = save.BlankPKM;
            pk.Species = (ushort)Species.Eevee;
            pk.PID = 123456; pk.TID16 = 111; pk.SID16 = 222;
            pk.OriginalTrainerName = "TEST"; pk.Nickname = "EEVEE"; pk.Language = (int)LanguageID.English;
            pk.Version = GameVersion.E; pk.CurrentLevel = 20; pk.Move1 = (ushort)Move.Tackle; pk.Move1_PP = 35; pk.Ball = 4;
            pk.RefreshChecksum();
            save.SetBoxSlotAtIndex(pk, 0, 0, EntityImportSettings.None);
        }
        return save.Write().ToArray();
    }

    /// <summary>
    /// A DS file whose header identifies as Platinum (valid CRC, executable regions inside the file, all zero code):
    /// enough for the library's checks and for the emulator to start, not a game.
    /// </summary>
    public static byte[] PlatinumHeader()
    {
        var rom = new byte[0x4000];
        "POKEMON PL"u8.CopyTo(rom);
        "CPUE"u8.CopyTo(rom.AsSpan(12));
        foreach (var (offset, value) in new[] { (0x20, 0x1000u), (0x24, 0x02000000u), (0x28, 0x02000000u), (0x2c, 0x800u),
                                                (0x30, 0x2000u), (0x34, 0x02380000u), (0x38, 0x02380000u), (0x3c, 0x800u) })
            BinaryPrimitives.WriteUInt32LittleEndian(rom.AsSpan(offset), value);
        ushort crc = 0xffff;
        foreach (var b in rom.AsSpan(0, 0x15e)) { crc ^= b; for (var i = 0; i < 8; i++) crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xa001 : crc >> 1); }
        BinaryPrimitives.WriteUInt16LittleEndian(rom.AsSpan(0x15e), crc);
        return rom;
    }

    /// <summary>A header-only GBA file that identifies as FireRed: enough for the library's checks, not a playable game.</summary>
    public static byte[] FireRedHeader()
    {
        var rom = new byte[0x400];
        "POKEMON FIRE"u8.CopyTo(rom.AsSpan(0xa0));
        "BPRE"u8.CopyTo(rom.AsSpan(0xac));
        rom[0xb2] = 0x96;
        byte sum = 0; foreach (var b in rom.AsSpan(0xa0, 0x1d)) sum -= b;
        rom[0xbd] = (byte)(sum - 0x19);
        return rom;
    }
}
