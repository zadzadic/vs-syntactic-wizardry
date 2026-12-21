using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace SyntacticWizardry.Game;

internal static class ComponentIcons
{
    private static readonly HashSet<string> Ids = new(StringComparer.Ordinal)
    {
        "alter", "box", "chain", "channel", "circle", "cone", "damage", "dig",
        "duration", "flight", "floating", "gravity", "homing", "light", "mark",
        "missile", "move", "protection", "restore", "rune", "siphon", "sphere",
        "storage", "target", "teleport", "temporary_block", "touch", "triangle"
    };

    internal static bool Has(string id) => Ids.Contains(id);

    internal static string Name(string id) =>
        Research.Nodes.FirstOrDefault(n => n.Id == id)?.Name ??
        string.Join(" ", id.Split('_').Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)));

    // Non-interactive overlays draw above the native button and below hover text.
    // Textures are cached and owned by the game renderer across dialog rebuilds.
    internal static void Add(GuiComposer composer, string id, ElementBounds bounds, bool dimmed = false)
    {
        if (Has(id)) composer.AddInteractiveElement(new IconElement(composer.Api, id, bounds, dimmed));
    }

    internal static void Highlight(GuiComposer composer, ElementBounds bounds, bool dropTarget)
    {
        composer.AddInteractiveElement(new HighlightElement(composer.Api, bounds, dropTarget));
    }

    private abstract class Overlay(ICoreClientAPI api, ElementBounds bounds) : GuiElement(api, bounds)
    {
        public override double DrawOrder => 0.1;
        public override bool IsPositionInside(int x, int y) => false;
    }

    private sealed class IconElement(ICoreClientAPI api, string id, ElementBounds bounds, bool dimmed) : Overlay(api, bounds)
    {
        private readonly AssetLocation asset = new("syntacticwizardry", "textures/gui/components/" + id + ".png");
        private readonly Vec4f tint = new(1, 1, 1, dimmed ? 0.45f : 1f);
        public override void RenderInteractiveElements(float dt)
        {
            int texture = api.Render.GetOrLoadTexture(asset);
            api.Render.Render2DTexture(texture, Bounds, 51, tint);
        }
    }

    private sealed class HighlightElement(ICoreClientAPI api, ElementBounds bounds, bool dropTarget) : Overlay(api, bounds)
    {
        public override void RenderInteractiveElements(float dt)
        {
            float t = Math.Max(1f, 1.5f * RuntimeEnv.GUIScale);
            float x = (float)Bounds.renderX + t, y = (float)Bounds.renderY + t;
            float w = (float)Bounds.OuterWidth - 2*t, h = (float)Bounds.OuterHeight - 2*t;
            int color = dropTarget ? unchecked((int)0xff8cd9ff) : unchecked((int)0xfff5c46e);
            api.Render.RenderRectangle(x, y, 52, w, t, color);
            api.Render.RenderRectangle(x, y+h-t, 52, w, t, color);
            api.Render.RenderRectangle(x, y, 52, t, h, color);
            api.Render.RenderRectangle(x+w-t, y, 52, t, h, color);
        }
    }
}
