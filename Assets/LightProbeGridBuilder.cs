using UnityEngine;
using UnityEditor;

public class LightProbeGridBuilder
{
    // ---------- VALUES ----------
    const int   CountX   = 5;
    const int   CountY   = 4;
    const int   CountZ   = 5;
    const float SizeX    = 400f;   // total width of the probe grid
    const float SizeY    = 300f;   // total height
    const float SizeZ    = 400f;   // total depth
    // ----------------------------

    [MenuItem("Tools/Build Light Probe Grid Around Selected")]
    static void Build()
    {
        var target = Selection.activeGameObject;
        if (target == null)
        {
            Debug.LogError("Select BakedTree (or any object at the island) first.");
            return;
        }

        // Center the grid on the selected object
        Vector3 center = target.transform.position;

        var go = new GameObject("LightProbes_Grid");
        go.transform.position = center;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;     // keep scale 1, so positions are in world units

        var group = go.AddComponent<LightProbeGroup>();
        var positions = new Vector3[CountX * CountY * CountZ];
        int i = 0;
        for (int x = 0; x < CountX; x++)
            for (int y = 0; y < CountY; y++)
                for (int z = 0; z < CountZ; z++)
                {
                    float fx = CountX > 1 ? x / (float)(CountX - 1) - 0.5f : 0f;
                    float fy = CountY > 1 ? y / (float)(CountY - 1) : 0f;     // from the center up
                    float fz = CountZ > 1 ? z / (float)(CountZ - 1) - 0.5f : 0f;
                    positions[i++] = new Vector3(fx * SizeX, fy * SizeY, fz * SizeZ);
                }
        group.probePositions = positions;

        Selection.activeGameObject = go;
        Debug.Log("Created " + positions.Length + " light probes around " + target.name);
    }
}