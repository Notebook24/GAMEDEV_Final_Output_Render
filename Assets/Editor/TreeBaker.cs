using UnityEngine;
using UnityEditor;

public class TreeBaker
{
    [MenuItem("Tools/Bake Selected Tree")]
    static void Bake()
    {
        var src = Selection.activeGameObject;
        var mf = src.GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(mf.sharedMesh);
        AssetDatabase.CreateAsset(mesh, "Assets/BakedTree.asset");

        var go = new GameObject("BakedTree");
        go.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
        go.transform.localScale = src.transform.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;

        var mr = go.AddComponent<MeshRenderer>();
        var bark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Bark.mat");
        var leaf = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Pink_Leaves_Material.mat");
        mr.sharedMaterials = new Material[] { bark, leaf };

        src.SetActive(false);
    }
}