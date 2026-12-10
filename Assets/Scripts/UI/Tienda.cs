using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using RiftDeck.Monetizacion;

namespace RiftDeck.UI
{
    /// <summary>
    /// Escena Tienda: cosméticos con el oro del juego y compra opcional para eliminar
    /// anuncios. Arma una tarjeta por cosmético a partir de la plantilla, filtra por
    /// pestaña y avisa lo que pasa. El botón atrás de Android (Escape) vuelve al menú.
    /// </summary>
    public class Tienda : MonoBehaviour
    {
        [SerializeField] DatosCosmetico[] catalogo;
        [SerializeField] ItemTienda plantilla;
        [SerializeField] RectTransform contenido;
        [SerializeField] UnityEngine.UI.ScrollRect desplazamiento;
        [Tooltip("0 Todo, 1 Dorsos, 2 Tapetes, 3 Efectos")]
        [SerializeField] UnityEngine.UI.Button[] pestanas;
        [SerializeField] Sprite dorsoMuestra;
        [SerializeField] TMP_FontAsset fuenteNumeros;
        [SerializeField] TMP_FontAsset fuenteBotones;
        [SerializeField] CanvasGroup grupoAviso;
        [SerializeField] TMP_Text aviso;
        [SerializeField] UnityEngine.UI.Image destello;
        [SerializeField] Sprite[] cuadrosDestello;
        [SerializeField] string escenaMenu = "Menu";
        [Header("Eliminar anuncios")]
        [SerializeField] UnityEngine.UI.Button botonEliminarAnuncios;
        [SerializeField] TMP_Text textoBotonEliminarAnuncios;
        [Header("Restaurar compras")]
        [SerializeField] UnityEngine.UI.Button botonRestaurarCompras;
        [SerializeField] TMP_Text textoBotonRestaurarCompras;

        readonly List<ItemTienda> items = new();
        Coroutine rutinaAviso;
        MonetizacionManager monetizacion;
        GameObject modalRestablecerAnuncios;

        public TMP_FontAsset FuenteNumeros => fuenteNumeros;
        public TMP_FontAsset FuenteBotones => fuenteBotones;

        void Awake()
        {
            plantilla.gameObject.SetActive(false);
            grupoAviso.alpha = 0;
            if (destello != null) destello.enabled = false;
            for (int i = 0; i < pestanas.Length; i++)
            {
                int indice = i;
                pestanas[i].onClick.AddListener(() => Filtrar(indice));
            }
        }

        void Start()
        {
            foreach (var c in catalogo)
            {
                var item = Instantiate(plantilla, contenido);
                item.gameObject.SetActive(true);
                item.Bind(c, this, dorsoMuestra);
                items.Add(item);
            }
            Filtrar(0);
        }

        void OnEnable()
        {
            Inventario.Cambio += RefrescarTodo;
            ConfigurarTextoBotonRestaurarCompras();
            ConectarMonetizacion();
        }

        void OnDisable()
        {
            Inventario.Cambio -= RefrescarTodo;
            if (monetizacion != null)
                monetizacion.AlCambiarEstadoAnuncios -= ActualizarBotonEliminarAnuncios;
            if (botonEliminarAnuncios != null)
                botonEliminarAnuncios.onClick.RemoveListener(ComprarEliminarAnuncios);
#if UNITY_EDITOR
            CerrarModalRestablecerAnuncios(); // el modal solo existe en el editor
#endif
            monetizacion = null;
        }

        void RefrescarTodo()
        {
            foreach (var i in items) i.Refrescar();
        }

        void Filtrar(int pestana)
        {
            for (int i = 0; i < pestanas.Length; i++)
            {
                bool activa = i == pestana;
                pestanas[i].GetComponent<UnityEngine.UI.Image>().color = activa ? PaletaUI.Oro : PaletaUI.Tinta;
                pestanas[i].GetComponentInChildren<TMP_Text>().color = activa ? PaletaUI.Tinta : PaletaUI.Blanco;
            }
            foreach (var item in items)
                item.gameObject.SetActive(pestana == 0 || (int)item.Datos.categoria == pestana - 1);
            desplazamiento.horizontalNormalizedPosition = 0;
        }

        void ConectarMonetizacion()
        {
            monetizacion = MonetizacionManager.Instancia;
            if (monetizacion != null)
                monetizacion.AlCambiarEstadoAnuncios += ActualizarBotonEliminarAnuncios;

            if (botonEliminarAnuncios != null)
            {
                botonEliminarAnuncios.onClick.RemoveListener(ComprarEliminarAnuncios);
                botonEliminarAnuncios.onClick.AddListener(ComprarEliminarAnuncios);
            }
            ActualizarBotonEliminarAnuncios();
        }

        void ActualizarBotonEliminarAnuncios()
        {
            if (botonEliminarAnuncios == null) return;

            bool disponible = monetizacion != null;
            bool sinAnuncios = disponible && monetizacion.SinAnuncios;
            botonEliminarAnuncios.interactable = disponible && !sinAnuncios;
            if (textoBotonEliminarAnuncios == null) return;

            if (sinAnuncios)
                textoBotonEliminarAnuncios.text = "¡ANUNCIOS ELIMINADOS!";
            else if (!disponible)
                textoBotonEliminarAnuncios.text = "Compra no disponible";
            else
                textoBotonEliminarAnuncios.text = "QUITAR ANUNCIOS";
        }

        void ComprarEliminarAnuncios()
        {
            if (monetizacion != null)
                monetizacion.ComprarEliminarAnuncios();
            else
                Debug.LogWarning("Tienda: MonetizacionManager no está disponible.", this);
        }

        public void RestaurarCompras()
        {
            if (monetizacion != null)
                monetizacion.RestaurarCompras();
            else
                Debug.LogWarning("Tienda: MonetizacionManager no está disponible para restaurar compras.", this);
        }

        public void AccionBotonRestaurarCompras()
        {
#if UNITY_EDITOR
            MostrarModalRestablecerAnuncios();
#else
            RestaurarCompras();
#endif
        }

        void ConfigurarTextoBotonRestaurarCompras()
        {
            if (textoBotonRestaurarCompras == null) return;

#if UNITY_EDITOR
            textoBotonRestaurarCompras.text = "Restablecer Anuncios";
#else
            textoBotonRestaurarCompras.text = "RESTAURAR";
#endif
            textoBotonRestaurarCompras.enableAutoSizing = true;
            textoBotonRestaurarCompras.fontSizeMin = 5f;
            textoBotonRestaurarCompras.fontSizeMax = textoBotonRestaurarCompras.fontSize;
        }

#if UNITY_EDITOR
        void MostrarModalRestablecerAnuncios()
        {
            if (modalRestablecerAnuncios != null) return;
            if (botonRestaurarCompras == null ||
                !(botonRestaurarCompras.transform.parent is RectTransform area))
            {
                Debug.LogError("Tienda: no se pudo abrir la confirmación; falta el botón o su contenedor UI.", this);
                return;
            }

            modalRestablecerAnuncios = new GameObject(
                "ModalRestablecerAnuncios",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image),
                typeof(CanvasGroup));
            var overlayRect = modalRestablecerAnuncios.GetComponent<RectTransform>();
            overlayRect.SetParent(area, false);
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;
            overlayRect.SetAsLastSibling();

            var overlayImage = modalRestablecerAnuncios.GetComponent<UnityEngine.UI.Image>();
            overlayImage.color = new Color(0.06f, 0.04f, 0.1f, 0.82f);

            var grupo = modalRestablecerAnuncios.GetComponent<CanvasGroup>();
            grupo.interactable = true;
            grupo.blocksRaycasts = true;

            float ancho = area.rect.width > 0 ? Mathf.Min(360f, area.rect.width - 24f) : 360f;
            ancho = Mathf.Max(220f, ancho);
            var panel = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image));
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.SetParent(overlayRect, false);
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(ancho, 180f);
            panel.GetComponent<UnityEngine.UI.Image>().color = PaletaUI.Noche;

            CrearTextoModal(panelRect, "Titulo", "RESTABLECER ANUNCIOS", new Vector2(0, 62),
                new Vector2(ancho - 24f, 28f), 10f, PaletaUI.Oro);
            CrearTextoModal(panelRect, "Descripcion",
                "Los anuncios volverán a mostrarse.\n¿Confirmas el restablecimiento?",
                new Vector2(0, 12), new Vector2(ancho - 30f, 54f), 8f, PaletaUI.Blanco);
            CrearBotonModal(panelRect, "Confirmar", "CONFIRMAR", new Vector2(-68, -58),
                PaletaUI.Oro, PaletaUI.Tinta, ConfirmarRestablecerAnuncios);
            CrearBotonModal(panelRect, "Cancelar", "CANCELAR", new Vector2(68, -58),
                PaletaUI.Violeta, PaletaUI.Blanco, CerrarModalRestablecerAnuncios);
        }

        void CrearTextoModal(
            Transform padre,
            string nombre,
            string contenidoTexto,
            Vector2 posicion,
            Vector2 tamano,
            float tamanoFuente,
            Color color)
        {
            var objeto = new GameObject(nombre, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            objeto.transform.SetParent(padre, false);
            var rect = objeto.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = posicion;
            rect.sizeDelta = tamano;

            var texto = objeto.GetComponent<TextMeshProUGUI>();
            texto.font = fuenteBotones;
            texto.text = contenidoTexto;
            texto.fontSize = tamanoFuente;
            texto.fontSizeMin = Mathf.Min(5f, tamanoFuente);
            texto.fontSizeMax = tamanoFuente;
            texto.enableAutoSizing = true;
            texto.alignment = TextAlignmentOptions.Center;
            texto.color = color;
            texto.raycastTarget = false;
        }

        void CrearBotonModal(
            Transform padre,
            string nombre,
            string etiqueta,
            Vector2 posicion,
            Color fondo,
            Color colorTexto,
            UnityEngine.Events.UnityAction accion)
        {
            var objeto = new GameObject(
                nombre,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image),
                typeof(UnityEngine.UI.Button),
                typeof(BotonPixel));
            objeto.transform.SetParent(padre, false);
            var rect = objeto.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = posicion;
            rect.sizeDelta = new Vector2(128f, 32f);

            var imagen = objeto.GetComponent<UnityEngine.UI.Image>();
            imagen.color = fondo;
            var boton = objeto.GetComponent<UnityEngine.UI.Button>();
            boton.targetGraphic = imagen;
            boton.onClick.AddListener(accion);

            var etiquetaUI = new GameObject(
                "Texto",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            etiquetaUI.transform.SetParent(objeto.transform, false);
            var etiquetaRect = etiquetaUI.GetComponent<RectTransform>();
            etiquetaRect.anchorMin = Vector2.zero;
            etiquetaRect.anchorMax = Vector2.one;
            etiquetaRect.offsetMin = new Vector2(4f, 2f);
            etiquetaRect.offsetMax = new Vector2(-4f, -2f);

            var texto = etiquetaUI.GetComponent<TextMeshProUGUI>();
            texto.font = fuenteBotones;
            texto.text = etiqueta;
            texto.fontSize = 8f;
            texto.fontSizeMin = 5f;
            texto.fontSizeMax = 8f;
            texto.enableAutoSizing = true;
            texto.alignment = TextAlignmentOptions.Center;
            texto.color = colorTexto;
            texto.raycastTarget = false;
        }

        void ConfirmarRestablecerAnuncios()
        {
            ResetearCompraEnEditor();
            CerrarModalRestablecerAnuncios();
        }

        void CerrarModalRestablecerAnuncios()
        {
            if (modalRestablecerAnuncios == null) return;
            Destroy(modalRestablecerAnuncios);
            modalRestablecerAnuncios = null;
        }

        /// <summary>Acción de prueba enlazable a un botón desde el Inspector del Editor.</summary>
        [ContextMenu("Pruebas/Resetear compra eliminar anuncios")]
        public void ResetearCompraEnEditor()
        {
            monetizacion = MonetizacionManager.Instancia;
            if (monetizacion != null)
            {
                monetizacion.ResetearCompraEnEditor();
                ActualizarBotonEliminarAnuncios();
            }
            else
                Debug.LogWarning("Tienda: MonetizacionManager no está disponible para resetear la compra.", this);
        }
#endif

        void Update()
        {
            var teclado = UnityEngine.InputSystem.Keyboard.current;
            if (teclado != null && teclado.escapeKey.wasPressedThisFrame) SceneManager.LoadScene(escenaMenu);
        }

        public void Comprado(ItemTienda item)
        {
            Avisar($"¡{item.Datos.nombre} es tuyo!", PaletaUI.Oro);
            if (destello != null && cuadrosDestello.Length > 0) StartCoroutine(Destello(item.transform));
        }

        public void Avisar(string texto, Color color)
        {
            aviso.text = texto;
            aviso.color = color;
            if (rutinaAviso != null) StopCoroutine(rutinaAviso);
            rutinaAviso = StartCoroutine(MostrarAviso());
        }

        IEnumerator MostrarAviso()
        {
            grupoAviso.alpha = 1;
            yield return new WaitForSecondsRealtime(1.4f);
            for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime)
            {
                // se apaga en 3 pasos, como el resto de la UI
                grupoAviso.alpha = 1 - Mathf.Floor(t / 0.25f * 3) / 3f;
                yield return null;
            }
            grupoAviso.alpha = 0;
        }

        IEnumerator Destello(Transform sobre)
        {
            destello.rectTransform.position = sobre.position;
            destello.enabled = true;
            foreach (var cuadro in cuadrosDestello)
            {
                destello.sprite = cuadro;
                yield return new WaitForSecondsRealtime(1f / 24f);
            }
            destello.enabled = false;
        }
    }
}
