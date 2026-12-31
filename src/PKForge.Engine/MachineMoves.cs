using System.Globalization;
using PKForge.Domain;
using PKHeX.Core;

namespace PKForge.Engine;

/// <summary>The move a machine teaches: its name, and its type, category and effect in the open game.</summary>
public sealed record MachineMove(string Name, MoveChoice Fact);

/// <summary>What a TM, HM or TR of the open game teaches. The same number is another move from one
/// game to the next, so it is read from PKHeX's own list for that game.</summary>
public static class MachineMoves
{
    /// <summary>Every machine of this game by its item id; none for a game whose list is not known.</summary>
    public static IReadOnlyDictionary<int, MachineMove> Of(ISaveEngineSession session)
    {
        var taught = new Dictionary<int, MachineMove>();
        if (session is not SaveEngineSession { SaveFile: { } save }) return taught;
        var names = GameInfo.GetStrings("en").GetItemStrings(save.Context, save.Version);
        var moves = GameInfo.Strings.Move;
        for (var id = 1; id < names.Length; id++)
            if (MoveOf(save, names[id]) is > 0 and var move && move < moves.Count)
                taught[id] = new MachineMove(moves[move], MoveFacts.Of(save, move));
        return taught;
    }

    private static int MoveOf(SaveFile save, string? name)
    {
        if (name is null) return 0;
        // PKHeX marks a few with the games that have them: "HM07 (G4)".
        if (name.IndexOf(" (", StringComparison.Ordinal) is > 0 and var mark) name = name[..mark];
        if (!ItemBankKeys.IsMachineName(name) || !int.TryParse(name.AsSpan(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return 0;
        return name[..2] switch
        {
            "HM" => Hidden(save, number - 1),
            "TR" => save.Context == EntityContext.Gen8 ? At(PersonalInfo8SWSH.MachineMovesRecord, number) : 0,
            _ => Technical(save, number),
        };
    }

    // Sword/Shield and Scarlet/Violet count from TM00; every other game from TM01.
    private static int Technical(SaveFile save, int number) => save.Context switch
    {
        EntityContext.Gen1 => number <= 50 ? At(PersonalInfo1.MachineMoves, number - 1) : 0,
        EntityContext.Gen2 => number <= 50 ? At(PersonalInfo2.MachineMoves, number - 1) : 0,
        EntityContext.Gen3 => At(PersonalInfo3.MachineMovesTechnical, number - 1),
        EntityContext.Gen4 => At(PersonalInfo4.MachineMovesTechnical, number - 1),
        EntityContext.Gen5 => number <= 95 ? At(PersonalInfo5BW.MachineMoves, number - 1) : 0,
        EntityContext.Gen6 => number <= 100 ? At(Machines6(save), number - 1) : 0,
        EntityContext.Gen7 => At(PersonalInfo7.MachineMoves, number - 1),
        EntityContext.Gen7b => At(LearnSource7GG.MachineMoves, number - 1),
        EntityContext.Gen8 => At(PersonalInfo8SWSH.MachineMovesTechnical, number),
        EntityContext.Gen8b => At(PersonalInfo8BDSP.MachineMoves, number - 1),
        EntityContext.Gen9 => At(PersonalInfo9SV.MachineMoves, number),
        EntityContext.Gen9a => At(PersonalInfo9ZA.MachineMoves, number - 1),
        _ => 0,
    };

    // Where one list holds both, the HMs follow the last TM.
    private static int Hidden(SaveFile save, int index) => index < 0 ? 0 : save.Context switch
    {
        EntityContext.Gen1 => At(PersonalInfo1.MachineMoves, 50 + index),
        EntityContext.Gen2 => At(PersonalInfo2.MachineMoves, 50 + index),
        EntityContext.Gen3 => At(PersonalInfo3.MachineMovesHidden, index),
        EntityContext.Gen4 => At(save is SAV4HGSS ? PersonalInfo4.MachineMovesHiddenHGSS : PersonalInfo4.MachineMovesHiddenDPPt, index),
        EntityContext.Gen5 => At(PersonalInfo5BW.MachineMoves, 95 + index),
        EntityContext.Gen6 => At(Machines6(save), 100 + index),
        _ => 0,
    };

    private static ReadOnlySpan<ushort> Machines6(SaveFile save) => save is SAV6XY ? LearnSource6XY.MachineMoves : LearnSource6AO.MachineMoves;

    private static int At(ReadOnlySpan<byte> moves, int index) => (uint)index < moves.Length ? moves[index] : 0;
    private static int At(ReadOnlySpan<ushort> moves, int index) => (uint)index < moves.Length ? moves[index] : 0;
}
