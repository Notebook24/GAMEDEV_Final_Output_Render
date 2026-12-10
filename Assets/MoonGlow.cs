using UnityEngine;

public class MoonGlow : MonoBehaviour
{
    const float Intensity = 3f;   // HDR multiplier; raise for a stronger glow
    static readonly Color MoonColor = new Color(1f, 0.96f, 0.84f, 1f);

    void Start()
    {
        var r = GetComponent<MeshRenderer>();
        var mat = r.material;   // instance, so the asset isn't modified
        Color c = MoonColor * Intensity;
        mat.SetColor("_BaseColor", c);
    }
}