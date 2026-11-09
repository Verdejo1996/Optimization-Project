using UnityEditor;
using UnityEngine;

public static class EnableInstancingInScene
{
    [MenuItem("Tools/Optimization/Enable GPU Instancing In Scene Materials")]
    public static void EnableInstancing()
    {
        Renderer[] renderers = Object.FindObjectsByType<Renderer>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        int changed = 0;

        foreach (Renderer renderer in renderers)
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null)
                    continue;

                if (!material.enableInstancing)
                {
                    material.enableInstancing = true;
                    EditorUtility.SetDirty(material);
                    changed++;
                }
            }
        }

        AssetDatabase.SaveAssets();

        Debug.Log($"GPU Instancing activado en {changed} materiales usados por la escena.");
    }
}