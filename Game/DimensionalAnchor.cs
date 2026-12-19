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
            .WithDescription("Syntactic Wizardry administrator commands")
            .RequiresPrivilege(Privilege.controlserver)
            .HandleWith(args => TextCommandResult.Success("Use /sw testlightning while aiming at a block."))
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
    internal void TrackAxialCore(BlockPos position) => renderer?.TrackAxialCore(position);
    internal void UntrackAxialCore(BlockPos position) => renderer?.UntrackAxialCore(position);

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
    private readonly HashSet<BlockPos> axialCores = new();
    private readonly MeshRef?[] tendrilMeshes = new MeshRef?[12];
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
        // The registered file program is owned by the shader registry.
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

        // Use the engine file loader, which expands vanilla GLSL includes.
        var program = api.Shader.NewShaderProgram();
        program.AssetDomain = "game";
        program.VertexShader = api.Shader.NewShader(EnumShaderType.VertexShader);
        program.FragmentShader = api.Shader.NewShader(EnumShaderType.FragmentShader);
        api.Shader.RegisterFileShaderProgram("rift", program);
        if (!program.Compile())
        {
            api.Logger.Warning("Anchor Rift file shader compilation failed.");
            return null;
        }
        fallback = program;
        return fallback;
    }

    internal void TrackAxialCore(BlockPos pos)
    {
        lock (axialCores) axialCores.Add(pos.Copy());
    }

    internal void UntrackAxialCore(BlockPos pos)
    {
        lock (axialCores) axialCores.Remove(pos);
    }

    // A continuous ribbon with UVs passing through the opaque center of the
    // game's Rift shader. The actual shader supplies its original color, noise,
    // scene sampling, feathered edges and depth rejection; no copied GLSL.
    private MeshRef GetTendril(int variant)
    {
        if (tendrilMeshes[variant] != null) return tendrilMeshes[variant]!;
        const int steps = 24;
        int vertices = (steps + 1) * 2;
        var mesh = new MeshData(vertices, steps * 6, true, false, true, true);
        mesh.xyz = new float[vertices * 3];
        mesh.uv = new float[vertices * 2];
        mesh.rgba = new byte[vertices * 4];
        mesh.indices = new int[steps * 6];
        var random = new Random(1031 + 137 * variant);
        float phase = (float)(random.NextDouble() * Math.PI * 2);
        float phase2 = (float)(random.NextDouble() * Math.PI * 2);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float taper = MathF.Sin(t * MathF.PI);
            float center = taper * (.14f * MathF.Sin(t * 9f + phase) + .043f * MathF.Sin(t * 31f + phase2));
            float width = .055f * (.20f + .80f * taper);
            // Fade only at the axial tips. Across the strip the Rift's own
            // radial falloff makes the sides translucent.
            float v = t < .12f ? .5f * t / .12f : t > .88f ? .5f + .5f * (t - .88f) / .12f : .5f;
            for (int side = 0; side < 2; side++)
            {
                int j = i * 2 + side;
                mesh.xyz[j * 3] = center + (side == 0 ? -width : width);
                mesh.xyz[j * 3 + 1] = t;
                mesh.xyz[j * 3 + 2] = 0;
                mesh.uv[j * 2] = side;
                mesh.uv[j * 2 + 1] = v;
                for (int channel = 0; channel < 4; channel++) mesh.rgba[j * 4 + channel] = 255;
            }
            if (i == steps) continue;
            int k = i * 6, n = i * 2;
            mesh.indices[k] = n; mesh.indices[k+1] = n+1; mesh.indices[k+2] = n+3;
            mesh.indices[k+3] = n; mesh.indices[k+4] = n+3; mesh.indices[k+5] = n+2;
        }
        mesh.VerticesCount = vertices;
        mesh.IndicesCount = steps * 6;
        return tendrilMeshes[variant] = api.Render.UploadMesh(mesh);
    }

    public void OnRenderFrame(float dt, EnumRenderStage stage)
    {
        BlockPos[] positions;
        lock (anchors) positions = anchors.ToArray();
        BlockPos[] cores;
        lock (axialCores) cores = axialCores.ToArray();
        if (api.World.Player?.Entity == null) return;
        elapsed = (elapsed + dt) % 628.3185f;
        if (positions.Length == 0 && cores.Length == 0) return;

        var viewer = api.World.Player.Entity.Pos;
        var nearby = positions.Where(p => p.dimension == viewer.Dimension
            && (p.X+.5-viewer.X)*(p.X+.5-viewer.X)
            + (p.Y+.5-viewer.Y)*(p.Y+.5-viewer.Y)
            + (p.Z+.5-viewer.Z)*(p.Z+.5-viewer.Z) < RenderRange*RenderRange).ToArray();
        var nearbyCores = cores.Where(p => p.dimension == viewer.Dimension
            && (p.X+.5-viewer.X)*(p.X+.5-viewer.X)
            + (p.Y+.5-viewer.Y)*(p.Y+.5-viewer.Y)
            + (p.Z+.5-viewer.Z)*(p.Z+.5-viewer.Z) < 32*32).ToArray();
        if (nearby.Length == 0 && nearbyCores.Length == 0) return;

        try
        {
            var shader = FindShader();
            if (shader == null) return;
            quad ??= api.Render.UploadMesh(QuadMeshUtil.GetQuad());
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

                // Each core has its own phase and interval. The strip shoots out
                // from the cap, briefly spans the gap, then thins away.
                foreach (var p in nearbyCores)
                {
                    uint hash = unchecked((uint)(p.X * 73856093 ^ p.Y * 19349663 ^ p.Z * 83492791 ^ p.dimension * 48611));
                    float interval = 3.2f + (hash % 23) * .11f;
                    float time = elapsed + (hash % 997) * .013f;
                    int cycle = (int)(time / interval);
                    float age = time - cycle * interval;
                    const float duration = .62f;
                    if (age >= duration) continue;
                    float grow = Math.Clamp(age / .16f, .01f, 1f);
                    float fade = Math.Clamp((duration - age) / .20f, .01f, 1f);
                    int variant = (int)((hash + (uint)cycle) % (uint)tendrilMeshes.Length);
                    float x = (float)(p.X + .5 - viewer.X);
                    float y = (float)(p.Y + 6.35 / 16.0 - viewer.Y);
                    float z = (float)(p.Z + .5 - viewer.Z);
                    float horizontal = MathF.Sqrt(x*x + z*z);
                    float c = horizontal > .0001f ? -z / horizontal : 1f;
                    float s = horizontal > .0001f ? x / horizontal : 0f;
                    transform.Identity();
                    transform.Translate(x, y, z);
                    var m = transform.Values;
                    m[0] = c; m[2] = s; m[8] = -s; m[10] = c;
                    // Model center is at 26.4/16 above the block; xidle bobs
                    // by half a model unit about this point.
                    transform.Scale(fade, (26.4f - 6.35f) / 16f * grow, fade);
                    transform.ReverseMul(api.Render.CameraMatrixOriginf);
                    shader.UniformMatrix("modelViewMatrix", transform.Values);
                    shader.Uniform("worldPos", new Vec4f(x,y,z,0));
                    shader.Uniform("riftIndex", (int)(hash % 1024));
                    api.Render.RenderMesh(GetTendril(variant));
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
        lock (axialCores) axialCores.Clear();
        foreach (var mesh in tendrilMeshes) mesh?.Dispose();
        quad?.Dispose();
        quad = null;
        // The registered file program is owned by the shader registry.
        fallback = null;
    }
}
