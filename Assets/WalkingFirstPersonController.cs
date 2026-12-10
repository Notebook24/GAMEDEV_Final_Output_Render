using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[RequireComponent(typeof(CharacterController))]
public class WalkingFirstPersonController : MonoBehaviour
{
    // ---------- ALL VALUES LIVE HERE ----------
    // Movement
    const float WalkSpeed        = 50f;
    const float SprintMultiplier = 2.5f;    // hold Left Ctrl
    const float FlyVertical      = 40f;     // Space up, Shift down
    const float MouseSensitivity = 0.1f;
    const float MaxPitch         = 45f;
    const float CameraHeight     = 35f;     // eye height above the feet

    // Character body
    const float BodyHeight = 1.8f;
    const float BodyRadius = 0.4f;
    const float StepOffset = 0.5f;

    // Walking audio (continuous loop while moving on the water)
    const float WalkVolume    = 0.7f;
    const float WalkPitchMin  = 1.0f;       // pitch rises to the max when sprinting
    const float WalkPitchMax  = 1.3f;
    const float MoveThreshold = 0.5f;       // speed needed to count as moving

    // Splash effects
    const float SplashScale        = 10f;   // raise for bigger splashes
    const float SplashForward      = 18f;   // how far ahead of you the splashes appear
    const float SplashSpread       = 6f;    // random side-to-side offset
    const float DropletInterval    = 0.12f; // seconds between droplet bursts while moving
    const int   DropletCount       = 8;
    const float DropletSpeedMin    = 6f;
    const float DropletSpeedMax    = 12f;
    const float DropletSizeMin     = 0.15f; // x SplashScale
    const float DropletSizeMax     = 0.35f;
    const float DropletLifetimeMin = 0.6f;
    const float DropletLifetimeMax = 1.0f;
    const float DropletGravity     = 2.0f;
    const float DropletConeAngle   = 22f;
    const float RingInterval       = 0.45f; // seconds between ripple rings while moving
    const float RingStartSize      = 0.3f;  // x SplashScale
    const float RingEndSize        = 5.0f;  // x SplashScale
    const float RingLifetime       = 1.2f;
    const float SplashHeight       = 0.2f;  // lift above the surface to avoid flicker
    static readonly Color SplashColor = new Color(0.75f, 0.9f, 1.4f, 1f);   // HDR, glows with Bloom
    // ------------------------------------------

    [SerializeField] AudioClip walkClip;        // drag WalkingOnWater here
    [SerializeField] Material splashMaterial;   // drag GlowParticle here

    CharacterController cc;
    Transform cam;
    AudioSource audioSrc;
    float pitch;
    float dropletTimer, ringTimer;
    ParticleSystem droplets, ring;

    void Start()
    {
        cc = GetComponent<CharacterController>();
        cc.height = BodyHeight;
        cc.radius = BodyRadius;
        cc.center = new Vector3(0f, BodyHeight * 0.5f, 0f);
        cc.stepOffset = StepOffset;

        Camera c = GetComponentInChildren<Camera>();
        if (c == null) { Debug.LogError("Main Camera must be a child of Person."); enabled = false; return; }
        cam = c.transform;
        cam.localPosition = new Vector3(0f, CameraHeight, 0f);

        foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;

        SetupAudio();
        BuildSplashEffects();
        Lock(true);
    }

    void SetupAudio()
    {
        // 1) Inspector slot, 2) Assets/Resources/WalkingOnWater, 3) generated fallback
        AudioClip clip = walkClip;
        string source = "Inspector slot";
        if (clip == null) { clip = Resources.Load<AudioClip>("WalkingOnWater"); source = "Resources folder"; }
        if (clip == null) { clip = MakeSplash(1); source = "GENERATED FALLBACK (your file was not found)"; }
        Debug.Log("Walking audio source: " + source + " | clip: " + clip.name);

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.clip = clip;
        audioSrc.loop = true;
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0f;
        audioSrc.volume = WalkVolume;
    }

    void Update()
    {
        var kb = Keyboard.current; var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (kb.escapeKey.wasPressedThisFrame) Lock(false);
        if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) Lock(true);
        if (Cursor.lockState != CursorLockMode.Locked) { StopWalkAudio(); return; }

        // Look
        Vector2 look = mouse.delta.ReadValue() * MouseSensitivity;
        transform.Rotate(0f, look.x, 0f, Space.World);
        pitch = Mathf.Clamp(pitch - look.y, -MaxPitch, MaxPitch);
        cam.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        // Horizontal movement
        float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
        float z = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
        Vector3 dir = transform.right * x + transform.forward * z;
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        bool sprint = kb.leftCtrlKey.isPressed;
        float speed = WalkSpeed * (sprint ? SprintMultiplier : 1f);

        // Space = up, Shift = down, nothing = hover (or stay pressed onto the water if you're on it)
        float vInput = (kb.spaceKey.isPressed ? 1f : 0f) - (kb.leftShiftKey.isPressed ? 1f : 0f);
        float vy;
        if (vInput != 0f)          vy = vInput * FlyVertical * (sprint ? SprintMultiplier : 1f);
        else if (cc.isGrounded)    vy = -2f;    // keeps you on the water so footsteps keep working
        else                       vy = 0f;     // hover in the air

        Vector3 move = dir * speed + Vector3.up * vy;

        Vector3 before = transform.position;
        cc.Move(move * Time.deltaTime);

        // Are we walking on the water right now?
        Vector3 d = transform.position - before; d.y = 0f;
        bool moving = d.magnitude / Mathf.Max(Time.deltaTime, 0.0001f) > MoveThreshold;
        bool walking = cc.isGrounded && moving;

        if (walking)
        {
            // Continuous walking audio
            audioSrc.pitch = sprint ? WalkPitchMax : WalkPitchMin;
            if (!audioSrc.isPlaying) audioSrc.Play();

            // Continuous splash animation
            dropletTimer -= Time.deltaTime;
            ringTimer -= Time.deltaTime;
            if (dropletTimer <= 0f) { dropletTimer = DropletInterval; EmitDroplets(); }
            if (ringTimer <= 0f)    { ringTimer = RingInterval;       EmitRing(); }
        }
        else
        {
            StopWalkAudio();
            dropletTimer = 0f;
            ringTimer = 0f;
        }
    }

    void StopWalkAudio()
    {
        if (audioSrc != null && audioSrc.isPlaying) audioSrc.Stop();
    }

    // ---------------- Splash effects ----------------

    Vector3 SplashPoint()
    {
        Vector3 flat = transform.forward; flat.y = 0f; flat.Normalize();
        Vector3 side = transform.right;
        return transform.position
             + flat * SplashForward
             + side * Random.Range(-SplashSpread, SplashSpread)
             + Vector3.up * SplashHeight;
    }

    void BuildSplashEffects()
    {
        Material baseMat = splashMaterial;
        string matSource = "Inspector slot";
        if (baseMat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh != null) { baseMat = new Material(sh); matSource = "auto-created URP Particles/Unlit"; }
        }
        if (baseMat == null)
        {
            Debug.LogError("WalkingFirstPersonController: no splash material. Drag GlowParticle into the Splash Material slot on Person.");
            return;
        }
        Debug.Log("Splash material: " + matSource);

        float s = SplashScale;

        // Droplets: small spray that falls back down
        droplets = CreateSystem("SplashDroplets", MakeDotTexture(), baseMat);
        var main = droplets.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(DropletLifetimeMin, DropletLifetimeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(DropletSpeedMin * s / 4f, DropletSpeedMax * s / 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(DropletSizeMin * s, DropletSizeMax * s);
        main.startColor = SplashColor;
        main.gravityModifier = DropletGravity;
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = droplets.emission; em.enabled = false;

        var shp = droplets.shape;
        shp.shapeType = ParticleSystemShapeType.Cone;
        shp.angle = DropletConeAngle;
        shp.radius = 0.3f * s;
        shp.rotation = new Vector3(-90f, 0f, 0f);

        SetFade(droplets, 0.05f, 0.5f);

        // Ripple ring: flat ring that expands and fades
        ring = CreateSystem("SplashRing", MakeRingTexture(), baseMat);
        var rm = ring.main;
        rm.loop = false;
        rm.playOnAwake = false;
        rm.startLifetime = RingLifetime;
        rm.startSpeed = 0f;
        rm.startSize = RingEndSize * s;
        rm.startColor = SplashColor;
        rm.maxParticles = 60;
        rm.simulationSpace = ParticleSystemSimulationSpace.World;

        var rem = ring.emission; rem.enabled = false;
        var rsh = ring.shape; rsh.enabled = false;

        var rsz = ring.sizeOverLifetime;
        rsz.enabled = true;
        float startFrac = RingStartSize / RingEndSize;
        rsz.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, startFrac), new Keyframe(1f, 1f)));

        SetFade(ring, 0.05f, 0.1f);

        ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
    }

    ParticleSystem CreateSystem(string name, Texture2D tex, Material baseMat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mat = new Material(baseMat);
        mat.mainTexture = tex;
        mat.SetTexture("_BaseMap", tex);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.One);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        return ps;
    }

    void EmitDroplets()
    {
        if (droplets == null) return;
        var p = new ParticleSystem.EmitParams { position = SplashPoint() };
        droplets.Emit(p, DropletCount);
    }

    void EmitRing()
    {
        if (ring == null) return;
        var p = new ParticleSystem.EmitParams { position = SplashPoint() };
        ring.Emit(p, 1);
    }

    static void SetFade(ParticleSystem ps, float fadeIn, float fadeOutStart)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn),
                    new GradientAlphaKey(0.8f, fadeOutStart), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static Texture2D MakeDotTexture()
    {
        const int sz = 64;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 mid = new Vector2(sz / 2f, sz / 2f);
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dd = Vector2.Distance(new Vector2(x, y), mid) / (sz / 2f);
                float a = Mathf.Sqrt(Mathf.Clamp01(1f - dd));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return tex;
    }

    static Texture2D MakeRingTexture()
    {
        const int sz = 128;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 mid = new Vector2(sz / 2f, sz / 2f);
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dd = Vector2.Distance(new Vector2(x, y), mid) / (sz / 2f);
                float a = Mathf.Clamp01(1f - Mathf.Abs(dd - 0.8f) / 0.12f);
                a *= a;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return tex;
    }

    // ---------------- Fallback sound (only used if your file isn't found) ----------------

    static AudioClip MakeSplash(int seed)
    {
        const int rate = 44100;
        int n = (int)(rate * 0.45f);
        var data = new float[n];
        var rng = new System.Random(seed * 7919);
        float lp = 0f;
        float b1 = 350f + seed * 90f, b2 = 650f + seed * 60f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float time = i / (float)rate;
            float env = Mathf.Pow(1f - t, 3f) * Mathf.Clamp01(i / 300f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.18f;
            float s = lp * env * 0.9f;
            float bubbleEnv = Mathf.Exp(-t * 9f);
            s += Mathf.Sin(2f * Mathf.PI * (b1 + 900f * t) * time) * bubbleEnv * 0.18f * (t > 0.05f ? 1f : 0f);
            s += Mathf.Sin(2f * Mathf.PI * (b2 + 500f * t) * time) * bubbleEnv * 0.12f * (t > 0.12f ? 1f : 0f);
            data[i] = Mathf.Clamp(s, -1f, 1f);
        }

        var clip = AudioClip.Create("GeneratedWaterStep", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static void Lock(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}