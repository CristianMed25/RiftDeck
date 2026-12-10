using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RiftDeck.EditorTools
{
    /// <summary>
    /// Re-guarda los .meta de los plugins de Firebase (todas las plataformas: Android, iOS,
    /// tvOS y escritorio x86_64) al formato actual. Quita los avisos
    /// "PluginImporter object at version 1, below the supported minimum (2)".
    /// Menú: Tools → RiftDeck → Actualizar .meta de plugins Firebase.
    /// </summary>
    public static class ActualizarMetasPlugins
    {
        [MenuItem("Tools/RiftDeck/Actualizar .meta de plugins Firebase")]
        static void Actualizar()
        {
            var rutas = new List<string>();
            foreach (var p in AssetDatabase.GetAllAssetPaths())
                if (p.StartsWith("Assets/Firebase/") || p.StartsWith("Assets/Plugins/"))
                    rutas.Add(p);

            AssetDatabase.ForceReserializeAssets(rutas, ForceReserializeAssetsOptions.ReserializeMetadata);
            AssetDatabase.Refresh();
            Debug.Log($"RiftDeck: {rutas.Count} .meta de Firebase/Plugins reserializados al formato actual.");
        }
    }
}
