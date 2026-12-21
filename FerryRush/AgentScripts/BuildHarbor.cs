// Scene builder for Ferry Rush. Run from the project root:
//   unity command script run --file AgentScripts/BuildHarbor.cs --entry BuildHarbor.All
// Rebuilds Assets/FerryRush/Scenes/Harbor.unity from scratch; safe to re-run.
using System.IO;
using FerryRush;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public static class BuildHarbor
{
    const string Root = "Assets/FerryRush";
    const string MatDir = Root + "/Materials";
    const string ScenePath = Root + "/Scenes/Harbor.unity";
    const string VolumePath = Root + "/Settings/HarborVolume.asset";

    static Shader s_Lit;

    public static string All()
    {
        foreach (var d in new[] { Root + "/Scenes", MatDir, Root + "/Settings" })
            Directory.CreateDirectory(d);
        AssetDatabase.Refresh();
        s_Lit = Shader.Find("Universal Render Pipeline/Lit");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var litBase = Mat("M_LitBase", Palette.Paint, 0.3f);
        var particle = LoadOrCreate("M_Particle", Shader.Find("Sprites/Default"));
        particle.color = Palette.Paint;
        EditorUtility.SetDirty(particle);

        var world = new GameObject("World").transform;
        BuildWorld(world);
        var sun = BuildLighting();
        BuildVolume();
        var (cam, gameplayCam, titleCam, titlePivot) = BuildCameras();

        // Systems
        var art = new GameObject("ArtKit").AddComponent<ArtKit>();
        art.litBase = litBase;
        art.particleBase = particle;

        var game = new GameObject("Game");
        var loop = game.AddComponent<GameLoop>();
        var board = new GameObject("Lot").AddComponent<Board>();
        var dock = new GameObject("Harbor").AddComponent<Dock>();
        board.dock = dock;
        dock.board = board;
        loop.board = board;
        loop.dock = dock;
        var tap = game.AddComponent<TapInput>();
        tap.board = board;
        tap.cam = cam;
        var director = game.AddComponent<CameraDirector>();
        director.gameplayCam = gameplayCam;
        director.titleCam = titleCam;
        director.titlePivot = titlePivot;

        var fx = new GameObject("FX");
        fx.AddComponent<CinemachineImpulseSource>();
        fx.AddComponent<FeelFx>();
        new GameObject("Audio").AddComponent<GameAudio>();

        BuildUI(cam);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        // One orientation: every screen is laid out for portrait.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.productName = "Ferry Rush";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 720;
        PlayerSettings.defaultScreenHeight = 1280;
        PlayerSettings.resizableWindow = true;
        AssetDatabase.SaveAssets();
        return "built " + ScenePath + " sun=" + sun.name;
    }

    // ---- Materials ----------------------------------------------------------------------

    static Material LoadOrCreate(string name, Shader shader)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader) m.shader = shader;
        return m;
    }

    static Material Mat(string name, Color c, float smooth = 0.3f, float emission = 0f)
    {
        var m = LoadOrCreate(name, s_Lit);
        m.SetColor("_BaseColor", c);
        m.color = c;
        m.SetFloat("_Smoothness", smooth);
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", c * emission);
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Palette.Shadow * 0f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material m, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        go.isStatic = true;
        return go;
    }

    static GameObject Prim(PrimitiveType t, Transform parent, string name, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        go.isStatic = true;
        return go;
    }

    // ---- World --------------------------------------------------------------------------

    static void BuildWorld(Transform w)
    {
        var water = Mat("M_Water", Palette.Water, 0.9f);
        var waterDeep = Mat("M_WaterDeep", Palette.WaterDeep, 0.9f);
        var quay = Mat("M_Quay", Palette.Dock, 0.15f);
        var quayEdge = Mat("M_QuayEdge", Palette.DockDark, 0.15f);
        var road = Mat("M_Road", Palette.AsphaltDark, 0.2f);
        var lot = Mat("M_Lot", Palette.Asphalt, 0.2f);
        var paint = Mat("M_Paint", Palette.Paint, 0.3f);
        var lotLine = Mat("M_LotLine", Color.Lerp(Palette.Asphalt, Palette.Paint, 0.5f), 0.3f);
        var grass = Mat("M_Grass", Palette.Grass, 0.1f);
        var shadow = Mat("M_Dark", Palette.Shadow, 0.3f);
        var accent = Mat("M_Accent", Palette.Accent, 0.4f);
        var lamp = Mat("M_Lamp", Palette.Accent, 0.6f, 2.2f);
        var coral = Mat("M_Coral", Palette.Coral, 0.35f);
        var mint = Mat("M_Mint", Palette.Mint, 0.35f);
        var sun = Mat("M_Sunflower", Palette.Sunflower, 0.35f);
        var violet = Mat("M_Violet", Palette.Violet, 0.35f);

        // Sea: a wide plane with a deeper band far out.
        Box(w, "Sea", new Vector3(0f, -0.6f, 10f), new Vector3(160f, 0.1f, 100f), water);
        Box(w, "SeaDeep", new Vector3(0f, -0.62f, 150f), new Vector3(600f, 0.1f, 200f), waterDeep);
        Box(w, "SeaWide", new Vector3(0f, -0.63f, 0f), new Vector3(600f, 0.1f, 600f), waterDeep);

        float minX = Layout.RoadW - 1.6f, maxX = Layout.RoadE + 1.6f;
        float minZ = Layout.RoadS - 2.4f, maxZ = Layout.PierZ;
        float cx = (minX + maxX) * 0.5f, cz = (minZ + maxZ) * 0.5f;
        // Quay slab (sits in the water), with a darker lip around its top edge.
        Box(w, "Quay", new Vector3(cx, -0.62f, cz), new Vector3(maxX - minX, 1.2f, maxZ - minZ), quay);
        Box(w, "QuayLipN", new Vector3(cx, -0.02f, maxZ - 0.1f), new Vector3(maxX - minX, 0.08f, 0.2f), quayEdge);
        Box(w, "QuayLipS", new Vector3(cx, -0.02f, minZ + 0.1f), new Vector3(maxX - minX, 0.08f, 0.2f), quayEdge);
        Box(w, "QuayLipW", new Vector3(minX + 0.1f, -0.02f, cz), new Vector3(0.2f, 0.08f, maxZ - minZ), quayEdge);
        Box(w, "QuayLipE", new Vector3(maxX - 0.1f, -0.02f, cz), new Vector3(0.2f, 0.08f, maxZ - minZ), quayEdge);
        // Sea wall below the lip, darker so the quay reads as a raised block.
        Box(w, "SeaWallS", new Vector3(cx, -0.35f, minZ - 0.01f), new Vector3(maxX - minX, 0.55f, 0.04f), quayEdge);

        // Ring road around the lot, and the lot itself.
        float rw = 1.3f;
        Box(w, "RoadRing", new Vector3(0f, -0.04f, (Layout.RoadS + Layout.RoadN) * 0.5f),
            new Vector3(Layout.RoadE - Layout.RoadW + rw, 0.06f, Layout.RoadN - Layout.RoadS + rw), road);
        Box(w, "Lot", new Vector3(0f, -0.03f, Layout.LotMaxZ * 0.5f),
            new Vector3(Layout.LotMaxX - Layout.LotMinX + 0.1f, 0.06f, Layout.LotMaxZ + 0.1f), lot);
        // Kerb around the lot.
        Box(w, "KerbS", new Vector3(0f, 0.0f, -0.08f), new Vector3(Layout.LotMaxX - Layout.LotMinX + 0.3f, 0.06f, 0.12f), quayEdge);
        Box(w, "KerbW", new Vector3(Layout.LotMinX - 0.08f, 0.0f, Layout.LotMaxZ * 0.5f), new Vector3(0.12f, 0.06f, Layout.LotMaxZ + 0.3f), quayEdge);
        Box(w, "KerbE", new Vector3(Layout.LotMaxX + 0.08f, 0.0f, Layout.LotMaxZ * 0.5f), new Vector3(0.12f, 0.06f, Layout.LotMaxZ + 0.3f), quayEdge);
        Box(w, "KerbN", new Vector3(0f, 0.0f, Layout.LotMaxZ + 0.08f), new Vector3(Layout.LotMaxX - Layout.LotMinX + 0.3f, 0.06f, 0.12f), quayEdge);
        // Parking grid.
        for (int i = 0; i <= Layout.LotW; i++)
        {
            float x = Layout.LotMinX + i * Layout.Cell;
            Box(w, "GridX" + i, new Vector3(x, 0.002f, Layout.LotMaxZ * 0.5f), new Vector3(0.04f, 0.01f, Layout.LotMaxZ), lotLine);
        }
        for (int j = 0; j <= Layout.LotH; j++)
        {
            float z = j * Layout.Cell;
            Box(w, "GridZ" + j, new Vector3(0f, 0.002f, z), new Vector3(Layout.LotMaxX - Layout.LotMinX, 0.01f, 0.04f), lotLine);
        }
        // Dashed centre line on the ring road.
        void Dashes(Vector3 a, Vector3 b)
        {
            float len = Vector3.Distance(a, b);
            var dir = (b - a).normalized;
            for (float s = 0.4f; s < len - 0.2f; s += 0.9f)
            {
                var p = a + dir * s;
                var size = Mathf.Abs(dir.x) > 0.5f ? new Vector3(0.4f, 0.01f, 0.06f) : new Vector3(0.06f, 0.01f, 0.4f);
                Box(w, "Dash", new Vector3(p.x, -0.005f, p.z), size, paint);
            }
        }
        Dashes(new Vector3(Layout.RoadW, 0, Layout.RoadS), new Vector3(Layout.RoadE, 0, Layout.RoadS));
        Dashes(new Vector3(Layout.RoadW, 0, Layout.RoadS), new Vector3(Layout.RoadW, 0, Layout.RoadN));
        Dashes(new Vector3(Layout.RoadE, 0, Layout.RoadS), new Vector3(Layout.RoadE, 0, Layout.RoadN));

        // Waiting bays: asphalt apron with painted bay lines and a yellow "wait" stripe.
        float bayMinZ = Layout.BayCenterZ - Layout.BayDepth * 0.5f, bayMaxZ = Layout.BayCenterZ + Layout.BayDepth * 0.5f;
        float bayW = Layout.Bays * Layout.BayWidth;
        Box(w, "BayApron", new Vector3(0f, -0.04f, (Layout.RoadN + bayMaxZ) * 0.5f + 0.1f),
            new Vector3(bayW + 0.4f, 0.06f, bayMaxZ - Layout.RoadN + 0.4f), road);
        for (int i = 0; i <= Layout.Bays; i++)
        {
            float x = -bayW * 0.5f + i * Layout.BayWidth;
            Box(w, "BayLine" + i, new Vector3(x, 0.0f, Layout.BayCenterZ), new Vector3(0.06f, 0.01f, Layout.BayDepth), paint);
        }
        Box(w, "BayBack", new Vector3(0f, 0.0f, bayMaxZ), new Vector3(bayW, 0.01f, 0.06f), paint);
        Box(w, "WaitStripe", new Vector3(0f, 0.0f, bayMinZ + 0.1f), new Vector3(bayW, 0.01f, 0.12f), accent);

        // West road continues north along the pier to the ferry gangway.
        float gx = Layout.GangwayX;
        float gTop = Layout.LaneZ(1) + 0.75f;
        Box(w, "GangwayRoad", new Vector3(gx, -0.04f, (Layout.RoadN + gTop) * 0.5f), new Vector3(rw, 0.06f, gTop - Layout.RoadN), road);
        // Pier deck out to the ferry's stern, planked.
        float sternX = Layout.FerryX - (Layout.LaneUnits * Layout.Cell + 1.4f) * 0.5f;
        float pierMinX = gx - 0.9f;
        float pz0 = Layout.PierZ - 0.2f, pz1 = Layout.LaneZ(1) + 0.9f;
        Box(w, "Pier", new Vector3((pierMinX + sternX) * 0.5f, -0.2f, (pz0 + pz1) * 0.5f), new Vector3(sternX - pierMinX, 0.36f, pz1 - pz0), quay);
        for (float z = pz0 + 0.2f; z < pz1; z += 0.35f)
            Box(w, "Plank", new Vector3((pierMinX + sternX) * 0.5f, -0.015f, z), new Vector3(sternX - pierMinX - 0.1f, 0.01f, 0.04f), quayEdge);
        for (int k = 0; k < 3; k++)
            Prim(PrimitiveType.Cylinder, w, "Piling", new Vector3(pierMinX + 0.2f + k * (sternX - pierMinX - 0.4f) / 2f, -0.6f, pz1 - 0.1f), new Vector3(0.3f, 0.6f, 0.3f), quayEdge);

        // Bollards and tyre fenders along the pier edge.
        for (float x = -bayW * 0.5f + 0.4f; x < maxX - 0.6f; x += 1.6f)
        {
            Prim(PrimitiveType.Cylinder, w, "Bollard", new Vector3(x, 0.12f, maxZ - 0.35f), new Vector3(0.22f, 0.12f, 0.22f), shadow);
            Prim(PrimitiveType.Sphere, w, "BollardCap", new Vector3(x, 0.26f, maxZ - 0.35f), new Vector3(0.28f, 0.12f, 0.28f), shadow);
            Prim(PrimitiveType.Cylinder, w, "Fender", new Vector3(x + 0.8f, -0.3f, maxZ + 0.05f), new Vector3(0.32f, 0.06f, 0.32f), shadow, new Vector3(90f, 0f, 0f));
        }

        // Grass verges on the south corners, with round trees.
        Box(w, "VergeSW", new Vector3(minX + 0.85f, -0.01f, minZ + 0.95f), new Vector3(1.5f, 0.04f, 1.6f), grass);
        Box(w, "VergeSE", new Vector3(maxX - 0.85f, -0.01f, minZ + 0.95f), new Vector3(1.5f, 0.04f, 1.6f), grass);
        Tree(w, new Vector3(minX + 0.8f, 0f, minZ + 0.9f), 1.0f, grass, quayEdge);
        Tree(w, new Vector3(maxX - 0.8f, 0f, minZ + 0.9f), 0.85f, grass, quayEdge);
        Box(w, "VergeE", new Vector3(maxX - 0.6f, -0.01f, Layout.LotMaxZ * 0.5f), new Vector3(0.9f, 0.04f, Layout.LotMaxZ - 1f), grass);
        Tree(w, new Vector3(maxX - 0.6f, 0f, 2.2f), 0.75f, grass, quayEdge);
        Tree(w, new Vector3(maxX - 0.6f, 0f, 6.2f), 0.9f, grass, quayEdge);
        Box(w, "VergeW", new Vector3(minX + 0.6f, -0.01f, Layout.LotMaxZ * 0.5f), new Vector3(0.9f, 0.04f, Layout.LotMaxZ - 1f), grass);
        Tree(w, new Vector3(minX + 0.6f, 0f, 4.3f), 0.8f, grass, quayEdge);

        // Lamp posts at the lot corners: a little warm glow (the scene's emissive accents).
        foreach (var p in new[] { new Vector3(minX + 0.6f, 0, 0.5f), new Vector3(maxX - 0.6f, 0, 0.5f),
                     new Vector3(minX + 0.6f, 0, Layout.LotMaxZ - 0.3f), new Vector3(maxX - 0.6f, 0, Layout.LotMaxZ - 0.3f) })
        {
            Prim(PrimitiveType.Cylinder, w, "LampPost", p + new Vector3(0, 0.7f, 0), new Vector3(0.08f, 0.7f, 0.08f), shadow);
            Prim(PrimitiveType.Sphere, w, "LampHead", p + new Vector3(0, 1.45f, 0), new Vector3(0.24f, 0.2f, 0.24f), lamp);
        }

        // Ticket booth beside the gangway: white walls, coral roof.
        var booth = new GameObject("TicketBooth").transform;
        booth.SetParent(w, false);
        booth.localPosition = new Vector3(gx - 1.25f, 0f, Layout.BayCenterZ + 0.6f);
        Box(booth, "Walls", new Vector3(0, 0.45f, 0), new Vector3(0.9f, 0.9f, 1.1f), paint);
        Box(booth, "Roof", new Vector3(0, 0.98f, 0), new Vector3(1.1f, 0.16f, 1.3f), coral);
        Box(booth, "Window", new Vector3(0.46f, 0.55f, 0), new Vector3(0.02f, 0.3f, 0.6f), shadow);
        Box(booth, "Awning", new Vector3(0.55f, 0.78f, 0), new Vector3(0.25f, 0.05f, 0.8f), accent, new Vector3(0, 0, -15f));

        // Cargo crates stacked east of the bays.
        var crates = new GameObject("Crates").transform;
        crates.SetParent(w, false);
        crates.localPosition = new Vector3(Layout.RoadE + 0.2f, 0f, Layout.BayCenterZ + 0.2f);
        Box(crates, "CrateA", new Vector3(0f, 0.3f, 0f), new Vector3(0.7f, 0.6f, 0.7f), sun, new Vector3(0, 8f, 0));
        Box(crates, "CrateB", new Vector3(0.1f, 0.3f, 0.8f), new Vector3(0.7f, 0.6f, 0.7f), violet, new Vector3(0, -5f, 0));
        Box(crates, "CrateC", new Vector3(0.05f, 0.85f, 0.4f), new Vector3(0.6f, 0.5f, 0.6f), mint, new Vector3(0, 20f, 0));
        Box(crates, "CrateD", new Vector3(0.0f, 0.3f, -0.85f), new Vector3(0.65f, 0.6f, 0.65f), coral, new Vector3(0, -12f, 0));

        // Lighthouse on a rock east of the berth: the harbor's landmark and light-story element.
        var lh = new GameObject("Lighthouse").transform;
        lh.SetParent(w, false);
        lh.localPosition = new Vector3(Layout.FerryX + 6.2f, 0f, Layout.FerryZ + 2.2f);
        Prim(PrimitiveType.Sphere, lh, "Rock", new Vector3(0, -0.5f, 0), new Vector3(2.6f, 1.4f, 2.2f), quayEdge);
        Prim(PrimitiveType.Cylinder, lh, "Tower", new Vector3(0, 1.2f, 0), new Vector3(0.9f, 1.2f, 0.9f), paint);
        for (int k = 0; k < 3; k++)
            Prim(PrimitiveType.Cylinder, lh, "Stripe" + k, new Vector3(0, 0.45f + k * 0.75f, 0), new Vector3(0.92f, 0.12f, 0.92f), coral);
        Prim(PrimitiveType.Cylinder, lh, "Gallery", new Vector3(0, 2.45f, 0), new Vector3(1.15f, 0.06f, 1.15f), shadow);
        Prim(PrimitiveType.Cylinder, lh, "Lantern", new Vector3(0, 2.75f, 0), new Vector3(0.6f, 0.28f, 0.6f), lamp);
        Prim(PrimitiveType.Sphere, lh, "Cap", new Vector3(0, 3.1f, 0), new Vector3(0.75f, 0.45f, 0.75f), coral);

        // Buoys on the water.
        foreach (var (p, m) in new[] { (new Vector3(-7.5f, -0.45f, Layout.FerryZ + 1.5f), coral), (new Vector3(9f, -0.45f, Layout.FerryZ - 3f), accent), (new Vector3(-8f, -0.45f, 4f), mint) })
        {
            Prim(PrimitiveType.Sphere, w, "Buoy", p, new Vector3(0.5f, 0.45f, 0.5f), m);
            Prim(PrimitiveType.Cylinder, w, "BuoyMast", p + new Vector3(0, 0.4f, 0), new Vector3(0.06f, 0.3f, 0.06f), shadow);
        }
    }

    static void Tree(Transform w, Vector3 p, float s, Material leaf, Material trunk)
    {
        var t = new GameObject("Tree").transform;
        t.SetParent(w, false);
        t.localPosition = p;
        Prim(PrimitiveType.Cylinder, t, "Trunk", new Vector3(0, 0.35f * s, 0), new Vector3(0.14f * s, 0.35f * s, 0.14f * s), trunk);
        Prim(PrimitiveType.Sphere, t, "Crown", new Vector3(0, 1.0f * s, 0), new Vector3(0.95f * s, 0.85f * s, 0.95f * s), leaf);
        Prim(PrimitiveType.Sphere, t, "Crown2", new Vector3(0.18f * s, 1.35f * s, 0.05f * s), new Vector3(0.6f * s, 0.55f * s, 0.6f * s), leaf);
    }

    // ---- Light ---------------------------------------------------------------------------

    static Light BuildLighting()
    {
        var go = new GameObject("Sun");
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = Palette.SunKey;
        l.intensity = 1.2f;
        l.shadows = LightShadows.Soft;
        l.shadowStrength = 0.8f;
        go.transform.rotation = Quaternion.Euler(44f, 60f, 0f); // from the west-south-west, across the play axis

        var sky = LoadOrCreate("M_Sky", Shader.Find("Skybox/Procedural"));
        sky.SetColor("_SkyTint", Palette.SkyTop);
        sky.SetColor("_GroundColor", Palette.SkyHorizon);
        sky.SetFloat("_AtmosphereThickness", 0.7f);
        sky.SetFloat("_Exposure", 1.15f);
        sky.SetFloat("_SunSize", 0.03f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.sun = l;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.AmbientSky;
        RenderSettings.ambientEquatorColor = Palette.AmbientEq;
        RenderSettings.ambientGroundColor = Palette.AmbientGnd;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Palette.SkyHorizon;
        RenderSettings.fogStartDistance = 50f;
        RenderSettings.fogEndDistance = 120f;
        return l;
    }

    static void BuildVolume()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
        if (profile) AssetDatabase.DeleteAsset(VolumePath);
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, VolumePath);
        T Add<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
        Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var bloom = Add<Bloom>();
        bloom.intensity.Override(0.35f);
        bloom.threshold.Override(1.1f);
        bloom.tint.Override(Palette.SunKey);
        var vig = Add<Vignette>();
        vig.intensity.Override(0.22f);
        vig.color.Override(Palette.Shadow);
        var ca = Add<ColorAdjustments>();
        ca.saturation.Override(8f);
        ca.contrast.Override(5f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var go = new GameObject("GlobalVolume");
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 1f;
        v.sharedProfile = profile;
    }

    // ---- Cameras -------------------------------------------------------------------------

    static (Camera, CinemachineCamera, CinemachineCamera, Transform) BuildCameras()
    {
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 36f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 220f;
        camGo.AddComponent<AudioListener>();
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var brain = camGo.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1.2f);
        brain.IgnoreTimeScale = true;
        camGo.transform.position = new Vector3(0f, 25f, -9f);

        var focus = new GameObject("GameplayFocus").transform;
        focus.position = new Vector3(0.2f, 0f, 8.6f);

        var gameplay = new GameObject("CM_Gameplay").AddComponent<CinemachineCamera>();
        gameplay.Priority = 10;
        gameplay.Lens.FieldOfView = 36f;
        gameplay.Lens.FarClipPlane = 220f;
        gameplay.Follow = focus;
        gameplay.LookAt = focus;
        var follow = gameplay.gameObject.AddComponent<CinemachineFollow>();
        follow.FollowOffset = new Vector3(0f, 30f, -19.6f);
        follow.TrackerSettings.BindingMode = BindingMode.WorldSpace;
        follow.TrackerSettings.PositionDamping = new Vector3(0.6f, 0.6f, 0.6f);
        var comp = gameplay.gameObject.AddComponent<CinemachineRotationComposer>();
        comp.Damping = new Vector2(0.5f, 0.5f);
        gameplay.gameObject.AddComponent<CinemachineImpulseListener>();

        var pivot = new GameObject("TitlePivot").transform;
        pivot.position = new Vector3(0.4f, 0f, 9.5f);
        var title = new GameObject("CM_Title").AddComponent<CinemachineCamera>();
        title.Priority = 20;
        title.Lens.FieldOfView = 42f;
        title.Lens.FarClipPlane = 220f;
        title.Follow = pivot;
        title.LookAt = pivot;
        var tf = title.gameObject.AddComponent<CinemachineFollow>();
        tf.FollowOffset = new Vector3(-6f, 11f, -17f);
        tf.TrackerSettings.BindingMode = BindingMode.LockToTargetWithWorldUp;
        tf.TrackerSettings.PositionDamping = Vector3.zero;
        var tc = title.gameObject.AddComponent<CinemachineRotationComposer>();
        tc.Composition.ScreenPosition = new Vector2(0f, 0.12f);
        tc.Damping = Vector2.zero;
        title.gameObject.AddComponent<CinemachineImpulseListener>();

        return (cam, gameplay, title, pivot);
    }

    // ---- UI ------------------------------------------------------------------------------

    static void BuildUI(Camera cam)
    {
        var go = new GameObject("UI") { layer = 5 };
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        var ui = go.AddComponent<GameUI>();
        ui.worldCamera = cam;

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        var module = es.AddComponent<InputSystemUIInputModule>();
        module.actionsAsset = InputSystem.actions;
    }
}
