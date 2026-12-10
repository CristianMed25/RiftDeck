using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RiftDeck.UI
{
    /// <summary>
    /// Punto de entrada al modo online desde el menú. Añade este componente a cualquier
    /// GameObject de la escena Menu: CLONA el botón del menú indicado (por defecto "Jugar")
    /// y coloca la copia justo debajo, dentro de la misma botonera, cambiándole el texto y el
    /// destino a la escena de búsqueda. Así hereda estilo, tamaño y layout idénticos.
    /// </summary>
    public class EntradaOnlineMenu : MonoBehaviour
    {
        [SerializeField] string escenaBuscar = "Buscar";
        [SerializeField] string etiqueta = "JUGAR ONLINE";
        [Tooltip("Nombre del botón del menú que se clona y bajo el cual se coloca la copia.")]
        [SerializeField] string botonReferencia = "Jugar";

        void Start()
        {
            var modelo = BuscarBoton(botonReferencia);
            if (modelo == null)
            {
                Debug.LogWarning($"EntradaOnlineMenu: no encontré el botón '{botonReferencia}' en la escena.");
                return;
            }

            var clon = Instantiate(modelo.gameObject, modelo.transform.parent);
            clon.name = "JugarOnline";
            clon.transform.SetSiblingIndex(modelo.transform.GetSiblingIndex() + 1);

            // Quitar la navegación heredada (IrAEscena → Modo) y apuntar a la búsqueda online.
            var ir = clon.GetComponent<IrAEscena>();
            if (ir != null) Destroy(ir);

            var btn = clon.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => SceneManager.LoadScene(escenaBuscar));
            }

            // Ocultar el icono heredado (p. ej. la espada) y centrar la etiqueta.
            foreach (var img in clon.GetComponentsInChildren<Image>(true))
                if (img.transform != clon.transform) img.enabled = false;

            var label = clon.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = etiqueta;
                label.alignment = TextAlignmentOptions.Center;
                var rt = (RectTransform)label.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        static Button BuscarBoton(string nombre)
        {
            foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
                if (b.gameObject.scene.IsValid() && b.name == nombre) return b;
            return null;
        }
    }
}
