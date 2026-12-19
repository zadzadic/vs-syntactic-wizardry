using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SyntacticWizardry.Game;

public sealed class DimensionalAnchorSystem : ModSystem
{
    private ICoreServerAPI? server;
    private WeatherSystemServer? weather;
    private AnchorRiftRenderer? renderer;
    private ICoreClientAPI? client;

    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockEntityClass("WizardryActiveDimensionalAnchor", typeof(ActiveDimensionalAnchor));
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        server = api;
        weather = api.ModLoader.GetModSystem<WeatherSystemServer>();
        weather.OnLightningImpactEnd += OnStrike;
        api.ChatCommands.GetOrCreate("sw")
            .BeginSubCommand("testlightning")
            .WithDescription("Spawn vanilla lightning at the selected block")
            .RequiresPrivilege(Privilege.controlserver)
            .RequiresPlayer()
            .HandleWith(args =>
            {
                var selection = args.Caller.Player.CurrentBlockSelection;
                if (selection == null) return TextCommandResult.Error("Aim at a block first.");
                var pos = selection.Position;
                weather.SpawnLightningFlash(new Vec3d(pos.X + 0.5, pos.Y + 1, pos.Z + 0.5));
                return TextCommandResult.Success("Lightning spawned.");
            })
            .EndSubCommand();
    }

    private void OnStrike(ref Vec3d impact, ref EnumHandling handling)
    {
        if (server == null) return;

        // The weather system resolves rod redirection before impact, then places
        // the lightning origin one block above the rain-map surface.
        var blocks = server.World.BlockAccessor;
        var rodPos = impact.AsBlockPos.DownCopy();
        var rod = blocks.GetBlock(rodPos);
        if (rod.Code == null || rod.Code.Domain != "game") return;
        string path = rod.Code.Path;
        if (path != "lightningrod" && !path.StartsWith("lightningrod-", StringComparison.Ordinal)) return;
        if (Math.Abs(impact.Y - rodPos.Y - 1) > 0.01) return;

        var anchorPos = rodPos.DownCopy();
        var current = blocks.GetBlock(anchorPos);
        if (current.Code == null || current.Code.Domain != "syntacticwizardry"
            || current.Code.Path != "dormantdimensionalanchor") return;

        var replacement = server.World.GetBlock(new AssetLocation("syntacticwizardry:activedimensionalanchor"));
        if (replacement == null || replacement.BlockId == 0) return;

        // No item drop. Repeated impact callbacks cannot activate a second time.
        blocks.SetBlock(0, rodPos);
        blocks.SetBlock(replacement.BlockId, anchorPos);
        server.Logger.Notification("Activated dimensional anchor at " + anchorPos);
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        client = api;
        renderer = new AnchorRiftRenderer(api);
        api.Event.RegisterRenderer(renderer, EnumRenderStage.AfterBlit, "wizardry-anchor-rift");
    }

    internal void Track(BlockPos position) => renderer?.Track(position);
    internal void Untrack(BlockPos position) => renderer?.Untrack(position);

    public override void Dispose()
    {
        if (weather != null) weather.OnLightningImpactEnd -= OnStrike;
        if (renderer != null)
        {
            client?.Event.UnregisterRenderer(renderer, EnumRenderStage.AfterBlit);
            renderer.Dispose();
        }
        base.Dispose();
    }
}

public sealed class ActiveDimensionalAnchor : BlockEntity
{
    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Client)
            api.ModLoader.GetModSystem<DimensionalAnchorSystem>().Track(Pos);
    }

    private void Untrack()
    {
        if (Api?.Side == EnumAppSide.Client)
            Api.ModLoader.GetModSystem<DimensionalAnchorSystem>().Untrack(Pos);
    }

    public override void OnBlockRemoved()
    {
        Untrack();
        base.OnBlockRemoved();
    }

    public override void OnBlockUnloaded()
    {
        Untrack();
        base.OnBlockUnloaded();
    }
}

internal sealed class AnchorRiftRenderer : IRenderer
{
    private readonly ICoreClientAPI api;
    private readonly HashSet<BlockPos> anchors = new();
    private readonly Matrixf transform = new();
    private MeshRef? quad;
    private IShaderProgram? fallback;
    private bool triedFallback;
    private bool reportedError;
    private float elapsed;

    public double RenderOrder => 0.051;
    public int RenderRange => 64;

    public AnchorRiftRenderer(ICoreClientAPI api)
    {
        this.api = api;
        api.Event.ReloadShader += ReloadShader;
    }

    private bool ReloadShader()
    {
        fallback?.Dispose();
        fallback = null;
        triedFallback = false;
        reportedError = false;
        return true;
    }

    internal void Track(BlockPos pos)
    {
        lock (anchors) anchors.Add(pos.Copy());
    }

    internal void Untrack(BlockPos pos)
    {
        lock (anchors) anchors.Remove(pos);
    }

    private IShaderProgram? FindShader()
    {
        // Borrow the game's normal Rift shader, not its Rift entity system.
        // Look up each frame so graphics-setting reloads do not leave a stale handle.
        IShaderProgram? normal = null;
        try { normal = api.Shader.GetProgramByName("rift"); }
        catch (Exception) { }
        if (normal != null && !normal.Disposed && !normal.LoadError) return normal;
        if (fallback != null && !fallback.Disposed && !fallback.LoadError) return fallback;
        if (triedFallback) return null;
        triedFallback = true;

        // If temporal rifts are disabled, try compiling the installed game shader
        // under a separate program name. No vanilla shader files are overwritten.
        var vsh = api.Assets.TryGet(new AssetLocation("game:shaders/rift.vsh"));
        var fsh = api.Assets.TryGet(new AssetLocation("game:shaders/rift.fsh"));
        if (vsh == null || fsh == null)
        {
            api.Logger.Warning("Anchor Rift shader assets not found; attempting file shader registration.");
            var fileProgram = api.Shader.NewShaderProgram();
            fileProgram.VertexShader = api.Shader.NewShader(EnumShaderType.VertexShader);
            fileProgram.FragmentShader = api.Shader.NewShader(EnumShaderType.FragmentShader);
            api.Shader.RegisterFileShaderProgram("rift", fileProgram);
            if (!fileProgram.Compile()) return null;
            fallback = fileProgram;
            return fallback;
        }
        var program = api.Shader.NewShaderProgram();
        program.AssetDomain = "game";
        program.VertexShader = api.Shader.NewShader(EnumShaderType.VertexShader);
        program.FragmentShader = api.Shader.NewShader(EnumShaderType.FragmentShader);
        program.VertexShader.Code = vsh.ToText();
        program.FragmentShader.Code = fsh.ToText();
        api.Shader.RegisterMemoryShaderProgram("swanchorrift", program);
        if (!program.Compile()) { api.Logger.Warning("Anchor Rift shader compilation failed."); return null; }
        fallback = program;
        return fallback;
    }

    public void OnRenderFrame(float dt, EnumRenderStage stage)
    {
        BlockPos[] positions;
        lock (anchors) positions = anchors.ToArray();
        if (positions.Length == 0 || api.World.Player?.Entity == null) return;

        var viewer = api.World.Player.Entity.Pos;
        var nearby = positions.Where(p => p.dimension == viewer.Dimension
            && (p.X+.5-viewer.X)*(p.X+.5-viewer.X)
            + (p.Y+.5-viewer.Y)*(p.Y+.5-viewer.Y)
            + (p.Z+.5-viewer.Z)*(p.Z+.5-viewer.Z) < RenderRange*RenderRange).ToArray();
        if (nearby.Length == 0) return;

        try
        {
            var shader = FindShader();
            if (shader == null) return;
            quad ??= api.Render.UploadMesh(QuadMeshUtil.GetQuad());
            elapsed = (elapsed + dt) % 628.3185f;
            var frame = api.Render.FrameBuffers[(int)EnumFrameBuffer.Primary];
            api.Render.GLDepthMask(false);
            try
            {
                shader.Use();
                shader.Uniform("rgbaFogIn", api.Render.FogColor);
                shader.Uniform("fogMinIn", api.Render.FogMin);
                shader.Uniform("fogDensityIn", api.Render.FogDensity);
                shader.Uniform("rgbaAmbientIn", api.Render.AmbientColor);
                shader.Uniform("rgbaLightIn", new Vec4f(1,1,1,1));
                shader.BindTexture2D("primaryFb", frame.ColorTextureIds[0], 0);
                shader.BindTexture2D("depthTex", frame.DepthTextureId, 1);
                shader.UniformMatrix("projectionMatrix", api.Render.CurrentProjectionMatrix);
                shader.Uniform("counter", elapsed);
                shader.Uniform("counterSmooth", 200f + 100f * (float)Math.Sin(elapsed / 24f));
                shader.Uniform("invFrameSize", 1f/api.Render.FrameWidth, 1f/api.Render.FrameHeight);

                foreach (var p in nearby)
                {
                    float x = (float)(p.X + .5 - viewer.X);
                    float y = (float)(p.Y + .5 - viewer.Y);
                    float z = (float)(p.Z + .5 - viewer.Z);
                    transform.Identity();
                    transform.Translate(x, y, z);
                    transform.ReverseMul(api.Render.CameraMatrixOriginf);
                    // Completely face the camera so the miniature rift is visible
                    // from every side of the glass ball, including above.
                    var m = transform.Values;
                    m[0]=1; m[1]=0; m[2]=0;
                    // Preserve vertical camera transform as in the vanilla Rift renderer.
                    m[8]=0; m[9]=0; m[10]=1;
                    transform.Scale(.48f, .48f, .48f);
                    shader.UniformMatrix("modelViewMatrix", m);
                    shader.Uniform("worldPos", new Vec4f(x,y,z,0));
                    shader.Uniform("riftIndex", 1);
                    api.Render.RenderMesh(quad);
                }
            }
            finally
            {
                shader.Stop();
                api.Render.GLDepthMask(true);
            }
        }
        catch (Exception ex)
        {
            if (!reportedError)
            {
                api.Logger.Warning("Dimensional anchor Rift visual failed: " + ex.Message);
                reportedError = true;
            }
        }
    }

    public void Dispose()
    {
        api.Event.ReloadShader -= ReloadShader;
        lock (anchors) anchors.Clear();
        quad?.Dispose();
        quad = null;
        fallback?.Dispose();
        fallback = null;
    }
}
