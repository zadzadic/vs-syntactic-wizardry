namespace SyntacticWizardry.Core;

public static class CastingRules {
 public const int MaximumCooldownMilliseconds=1000;
 public static int CooldownMilliseconds(int configured)=>Math.Clamp(configured,0,MaximumCooldownMilliseconds);
 public static bool Ready(long now,long nextCast)=>now>=nextCast;
 // Native repeat events may recast ordinary spells. Channel has its own refresh schedule.
 public static bool CanStart(bool firstEvent, bool channel)=>firstEvent||!channel;
}
