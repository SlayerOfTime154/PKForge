using PKForge.Domain;
using PKForge.Engine;
using PKHeX.Core;
using Xunit;

namespace PKForge.Engine.Tests;

/// <summary>A machine's number says nothing by itself: TM24 is another move from one game to the next.</summary>
public sealed class MachineMovesTests
{
    private static SaveEngineSession Blank(GameVersion version) =>
        new(BlankSaveFile.Get(version, "PKForge", LanguageID.English), null);

    private static int IdOf(SaveEngineSession session, string name) =>
        Array.IndexOf(GameInfo.GetStrings("en").GetItemStrings(session.SaveFile.Context, session.SaveFile.Version), name);

    [Theory]
    [InlineData(GameVersion.RD, "TM24", Move.Thunderbolt)]
    [InlineData(GameVersion.RD, "HM05", Move.Flash)]
    [InlineData(GameVersion.C, "TM24", Move.DragonBreath)]
    [InlineData(GameVersion.C, "HM06", Move.Whirlpool)]
    [InlineData(GameVersion.E, "TM26", Move.Earthquake)]
    [InlineData(GameVersion.E, "HM08", Move.Dive)]
    [InlineData(GameVersion.FR, "TM29", Move.Psychic)]
    [InlineData(GameVersion.Pt, "HM05", Move.Defog)]
    [InlineData(GameVersion.HG, "HM05", Move.Whirlpool)]
    [InlineData(GameVersion.HG, "HM08 (G4)", Move.RockClimb)]
    [InlineData(GameVersion.HG, "TM92", Move.TrickRoom)]
    [InlineData(GameVersion.B2, "TM95", Move.Snarl)]
    [InlineData(GameVersion.B2, "HM06", Move.Dive)]
    [InlineData(GameVersion.X, "TM94", Move.RockSmash)]
    [InlineData(GameVersion.OR, "TM94", Move.SecretPower)]
    [InlineData(GameVersion.OR, "HM07", Move.Dive)]
    [InlineData(GameVersion.US, "TM01", Move.WorkUp)]
    [InlineData(GameVersion.GP, "TM01", Move.Headbutt)]
    [InlineData(GameVersion.SW, "TM00", Move.MegaPunch)]
    [InlineData(GameVersion.SW, "TR00", Move.SwordsDance)]
    [InlineData(GameVersion.BD, "TM93", Move.Cut)]
    [InlineData(GameVersion.SL, "TM001", Move.TakeDown)]
    [InlineData(GameVersion.SL, "TM126", Move.Thunderbolt)]
    [InlineData(GameVersion.ZA, "TM001", Move.Headbutt)]
    public void AMachineNamesTheMoveItTeachesInItsOwnGame(GameVersion version, string machine, Move move)
    {
        using var session = Blank(version);
        var id = IdOf(session, machine);
        Assert.True(id > 0, $"{machine} is no item of {version}.");

        var taught = MachineMoves.Of(session).GetValueOrDefault(id);

        Assert.NotNull(taught);
        Assert.Equal((int)move, taught.Fact.Id);
        Assert.Equal(GameInfo.Strings.Move[(int)move], taught.Name);
    }

    [Theory]
    [InlineData(GameVersion.RD)]
    [InlineData(GameVersion.C)]
    [InlineData(GameVersion.E)]
    [InlineData(GameVersion.HG)]
    [InlineData(GameVersion.B2)]
    [InlineData(GameVersion.X)]
    [InlineData(GameVersion.OR)]
    [InlineData(GameVersion.US)]
    [InlineData(GameVersion.GP)]
    [InlineData(GameVersion.SW)]
    [InlineData(GameVersion.BD)]
    [InlineData(GameVersion.SL)]
    [InlineData(GameVersion.ZA)]
    public void EveryMachineTheBagTakesTeachesAMoveOfItsOwn(GameVersion version)
    {
        using var session = Blank(version);
        var names = GameInfo.GetStrings("en").GetItemStrings(session.SaveFile.Context, session.SaveFile.Version);
        // By name: Gen 1 keeps them among its other items.
        var machines = session.GetBag().SelectMany(pouch => session.GetPouchLegalItems(pouch.Name)).Distinct()
            .Where(id => names[id] is { Length: > 3 } name && (name[..2] is "TM" or "HM" or "TR") && char.IsAsciiDigit(name[2])).ToArray();
        Assert.NotEmpty(machines);

        var taught = MachineMoves.Of(session);
        var untaught = machines.Where(id => !taught.ContainsKey(id)).ToArray();
        var moves = machines.Where(taught.ContainsKey).Select(id => taught[id].Fact.Id).ToArray();

        Assert.Empty(untaught);
        Assert.Equal(moves.Length, moves.Distinct().Count());
    }

    [Fact]
    public void AnythingElseTeachesNothing()
    {
        using var session = Blank(GameVersion.E);
        var taught = MachineMoves.Of(session);
        Assert.Equal(58, taught.Count); // 50 TMs and 8 HMs
        Assert.DoesNotContain(IdOf(session, "Potion"), taught.Keys);
    }
}
