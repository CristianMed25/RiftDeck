using UnityEngine;

namespace RiftDeck.UI
{
    [CreateAssetMenu(menuName = "RiftDeck/Catálogo de cosméticos", fileName = "CatalogoCosmeticos")]
    public sealed class CatalogoCosmeticos : ScriptableObject
    {
        const string RutaRecursos = "Cosmeticos/CatalogoCosmeticos";

        [SerializeField] DatosCosmetico[] cosmeticos;
        static CatalogoCosmeticos instancia;

        public static DatosCosmetico Resolver(CategoriaCosmetico categoria, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            if (instancia == null)
            {
                instancia = Resources.Load<CatalogoCosmeticos>(RutaRecursos);
                if (instancia == null)
                {
                    Debug.LogError(
                        $"CatalogoCosmeticos: no se pudo cargar Resources/{RutaRecursos}.");
                    return null;
                }
            }

            if (instancia.cosmeticos == null)
            {
                Debug.LogError("CatalogoCosmeticos: el catálogo no contiene cosméticos.", instancia);
                return null;
            }

            foreach (var cosmetico in instancia.cosmeticos)
                if (cosmetico != null && cosmetico.categoria == categoria && cosmetico.id == id)
                    return cosmetico;

            Debug.LogError(
                $"CatalogoCosmeticos: no se encontró el cosmético '{id}' de categoría '{categoria}'.");
            return null;
        }
    }
}
