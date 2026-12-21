namespace SyntacticWizardry.Core;

// Transient visual state. No open flag is persisted with the physical book.
public readonly record struct SpellbookMotion(float StartFraction, bool Opening, long StartedAt)
{
    public const int IdleMilliseconds = 15000;
    public const int AnimationMilliseconds = 600;
    public const int FrameCount = 32;
    public const float OpenAngle = 170f;

    public float Fraction(long now)
    {
        float elapsed = Math.Max(0, now - StartedAt) / (float)AnimationMilliseconds;
        return Math.Clamp(StartFraction + (Opening ? elapsed : -elapsed), 0f, 1f);
    }

    public SpellbookMotion Retarget(bool open, long now, bool instant = false)
        => instant ? new(open ? 1f : 0f, open, now)
            : open == Opening ? this : new(Fraction(now), open, now);

    public int Frame(long now)
    {
        float t = Fraction(now);
        return (int)MathF.Round(t * t * (3f - 2f * t) * FrameCount);
    }

    public static float Angle(int frame) => OpenAngle * Math.Clamp(frame, 0, FrameCount) / FrameCount;
    public static long IdleDeadline(long now) => now + IdleMilliseconds;
}

public static class SpellbookSelectionRules
{
    public const int Count = 10;
    public static int Normalize(int index) => Math.Clamp(index, 0, Count - 1);
    public static int Cycle(int index, int delta) => (Normalize(index) + Math.Sign(delta) + Count) % Count;
}
