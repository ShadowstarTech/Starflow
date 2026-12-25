using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace Starflow;

// The recruitment form behind Party Finder. The game fills the form in from here when you press Recruit Members, so
// Starflow only sets what you would have typed. Posting it is still up to you.
internal static unsafe class PartyFinder
{
    public static string Comment()
    {
        var finder = AgentLookingForGroup.Instance();
        return finder is null ? string.Empty : finder->StoredRecruitmentInfo.CommentString;
    }

    public static bool Ready => AgentLookingForGroup.Instance() is not null;

    // The choices on the form as it was last left, or null before it was used.
    public static PartyFinderText.Setup? Current()
    {
        var finder = AgentLookingForGroup.Instance();
        if (finder is null) return null;
        ref var form = ref finder->StoredRecruitmentInfo;
        var goal = (int)form.Objective;
        var speaks = (int)form.LanguageFlags & 15;
        if (!BitOperations.IsPow2(goal) || goal > 8 || speaks == 0) return null;
        // 0 is on for the world switch.
        return new(BitOperations.Log2((uint)goal), form.BeginnerFriendly == 1, speaks, form.LimitRecruitingToWorld == 0, form.OnePlayerPerJob == 1);
    }

    public static bool Fill(string comment, PartyFinderText.Setup? setup, out string error)
    {
        error = string.Empty;
        var finder = AgentLookingForGroup.Instance();
        if (finder is null)
        {
            error = "Party Finder isn't ready yet.";
            return false;
        }
        ref var form = ref finder->StoredRecruitmentInfo;
        form.CommentString = comment;
        if (setup is null) return true;
        form.Objective = (AgentLookingForGroup.Objective)(1 << setup.Objective);
        form.BeginnerFriendly = (byte)(setup.Beginners ? 1 : 0);
        form.LanguageFlags = (AgentLookingForGroup.Language)setup.Speaks;
        form.LimitRecruitingToWorld = (byte)(setup.WorldOnly ? 0 : 1);
        form.OnePlayerPerJob = (byte)(setup.OnePerJob ? 1 : 0);
        return true;
    }
}
