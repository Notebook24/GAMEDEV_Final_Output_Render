using UnityEngine;
using UnityEngine.Rendering;

public class MagicTreeEffects : MonoBehaviour
{
    // ---------- ALL VALUES LIVE HERE (consts are hidden from the Inspector) ----------
    // Overall
    const float Density = 1f;            // multiplies every particle rate
    const float SizeBoost = 1f;          // multiplies every particle size

    // Canopy lights
    const int   LightCount      = 4;
    const float LightBase       = 6f;
    const float LightPulseAmp   = 2f;
    const float LightPulseSpeed = 1.2f;
    const float LightRangeMul   = 0.8f;  // x tree height

    // Falling dust
    const float FallRate     = 80f;
    const float FallLifetime = 5f;
    const float FallSizeMin  = 0.05f;    // x scale
    const float FallSizeMax  = 0.075f;
    const int   FallMax      = 1500;
    const float FallDrift    = 1.0f;     // x scale

    // Orbiting dust rings
    const int   OrbitRings     = 3;
    const float OrbitRate      = 40f;
    const float OrbitLifetime  = 10f;
    const float OrbitSizeMin   = 0.15f;  // x scale
    const float OrbitSizeMax   = 0.35f;
    const int   OrbitMax       = 1200;
    const float OrbitSpeed     = 0.15f;   // radians/sec, alternates direction per ring
    const float OrbitRadiusMul = 9.0f;   // x tree half-width
    const float OrbitRadiusStep = 0.2f;  // each ring is this much wider
    const float OrbitBob       = 1.0f;   // x scale

    // Same pale pink as the leaf Emission color (base color x HDR intensity)
    const float GlowIntensity = 1.6f;   // lower = pinker, higher = whiter/brighter
    static readonly Color LeafPink  = new Color(1f, 0.35f, 0.7f, 1f);   // saturated cherry-blossom pink
    static readonly Color LeafWhite = new Color(1f, 0.5f, 0.8f, 1f);    // lighter pink, not white

    static readonly Color Pink      = LeafPink;
    static readonly Color PinkGlow  = LeafPink  * GlowIntensity;
    static readonly Color WhiteGlow = LeafWhite * GlowIntensity;
    // ---------------------------------------------------------------------------------

    [SerializeField] Material particleMaterial;   // only Inspector slot (an asset, not a number)

    GameObject root;
    Light[] lights;
    float[] phase;
    float scale;

    void Start()
    {
        Transform t = transform.Find("BakedTree");
        MeshRenderer mr = t != null ? t.GetComponent<MeshRenderer>() : GetComponentInChildren<MeshRenderer>();
        if (mr == null) { Debug.LogError("MagicTreeEffects: no tree mesh found."); return; }
        if (particleMaterial == null) { Debug.LogError("MagicTreeEffects: assign GlowParticle to Particle Material."); return; }

        Bounds b = mr.bounds;
        scale = Mathf.Max(b.size.y, 1f) / 10f * SizeBoost;   // everything scales with the tree
        Debug.Log("MagicTreeEffects: tree height " + b.size.y + ", effect scale " + scale);

        root = new GameObject("MagicEffects_Generated");

        BuildLights(b);
        BuildFalling(b);
        BuildOrbits(b);
    }

    void BuildLights(Bounds b)
    {
        lights = new Light[LightCount];
        phase = new float[LightCount];
        Vector3 c = b.center, e = b.extents;
        for (int i = 0; i < LightCount; i++)
        {
            float a = i * Mathf.PI * 2f / LightCount;
            var go = new GameObject("CanopyLight" + i);
            go.transform.SetParent(root.transform);
            go.transform.position = c + new Vector3(
                Mathf.Cos(a) * e.x * 0.5f,
                e.y * 0.3f * (i % 2 == 0 ? 1f : -0.2f),
                Mathf.Sin(a) * e.z * 0.5f);

            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Pink;
            l.intensity = LightBase;
            l.range = b.size.y * LightRangeMul;
            l.shadows = LightShadows.None;
            lights[i] = l;
            phase[i] = i * 1.7f;
        }
    }

    ParticleSystem MakeSystem(string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform);
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mat = new Material(particleMaterial);
        var glow = MakeGlowTexture();
        mat.mainTexture = glow;
        mat.SetTexture("_BaseMap", glow);
        // force transparent + additive so it works even if the asset was set up wrong
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        return ps;
    }

    void BuildFalling(Bounds b)
    {
        Vector3 c = b.center, e = b.extents;
        var ps = MakeSystem("FallingDust", new Vector3(c.x, c.y + e.y * 0.5f, c.z));

        var main = ps.main;
        main.loop = true;
        main.startLifetime = FallLifetime;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(FallSizeMin * scale, FallSizeMax * scale);
        main.startColor = new ParticleSystem.MinMaxGradient(PinkGlow, WhiteGlow);
        main.maxParticles = FallMax;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.rateOverTime = FallRate * Density;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(e.x * 1.6f, e.y * 0.8f, e.z * 1.6f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = 0f;
        vel.y = -(b.size.y * 0.9f) / FallLifetime;   // reaches the ground by end of life
        vel.z = 0f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = FallDrift * scale;
        noise.frequency = 0.3f;

        SetFade(ps);
        ps.Play();
    }

    void BuildOrbits(Bounds b)
    {
        Vector3 c = b.center, e = b.extents;
        for (int i = 0; i < OrbitRings; i++)
        {
            float h = c.y + e.y * (-0.1f + 0.45f * i);
            var ps = MakeSystem("OrbitDust" + i, new Vector3(c.x, h, c.z));

            var main = ps.main;
            main.loop = true;
            main.startLifetime = OrbitLifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(OrbitSizeMin * scale, OrbitSizeMax * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(PinkGlow, WhiteGlow);
            main.maxParticles = OrbitMax;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var em = ps.emission;
            em.rateOverTime = OrbitRate * Density;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.rotation = new Vector3(-90f, 0f, 0f);          // lay the circle flat (XZ plane)
            sh.radius = Mathf.Max(e.x, e.z) * (OrbitRadiusMul + OrbitRadiusStep * i);
            sh.radiusThickness = 0.4f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = 0f; vel.y = 0f; vel.z = 0f;               // all three must share a mode
            vel.orbitalX = 0f;
            vel.orbitalY = OrbitSpeed * (i % 2 == 0 ? 1f : -1f);
            vel.orbitalZ = 0f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = OrbitBob * scale;
            noise.frequency = 0.25f;

            SetFade(ps);
            ps.Play();
        }
    }

    void SetFade(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f),
                    new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static Texture2D MakeGlowTexture()
    {
        const int s = 64;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 mid = new Vector2(s / 2f, s / 2f);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), mid) / (s / 2f);
                float a = Mathf.Clamp01(1f - d);
                a *= a;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return tex;
    }

    void Update()
    {
        if (lights == null) return;
        for (int i = 0; i < lights.Length; i++)
            lights[i].intensity = LightBase + Mathf.Sin(Time.time * LightPulseSpeed + phase[i]) * LightPulseAmp;
    }

    void OnDestroy() { if (root != null) Destroy(root); }
}