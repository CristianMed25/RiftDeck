using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RiftDeck.UI
{
    /// <summary>
    /// Pantalla de sabotaje (pantalla 7 del mockup, en horizontal): tapa el combate con un velo
    /// Noche, muestra la carta volteada en grande, qué hace y los botones de respuesta. Se arma
    /// por código a partir de piezas que ya están en la escena (fuentes del aviso y el botón
    /// JUGAR como molde), así no hay que tocar la escena a mano.
    /// </summary>
    public class PantallaSabotaje : MonoBehaviour
    {
        CanvasGroup grupo;
        TMP_Text titulo, subtitulo, texto;
        RectTransform lugarCarta, filaBotones;
        GameObject moldeBoton;
        readonly List<GameObject> creados = new List<GameObject>();
        int elegido = -2;
        TMP_FontAsset fuenteCuerpo, fuenteMolde;
        Material materialMolde;

        // VT323 solo es nítida en múltiplos de 25 px; Silkscreen en múltiplos de 8
        static readonly float[] TamanosVT323 = { 50, 25 };
        static readonly float[] TamanosMolde = { 16, 8 };

        /// <summary>Crea la pantalla al final del Canvas.</summary>
        public static PantallaSabotaje Crear(Transform canvas, TMP_Text moldeTitulo, TMP_Text moldeTexto, GameObject moldeBoton,
            TMP_FontAsset fuenteCuerpo = null)
        {
            var go = new GameObject("PantallaSabotaje", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.layer = canvas.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var fondo = go.GetComponent<Image>();
            fondo.color = new Color(PaletaUI.Tinta.r, PaletaUI.Tinta.g, PaletaUI.Tinta.b, 0.92f);
            var p = go.AddComponent<PantallaSabotaje>();
            p.grupo = go.GetComponent<CanvasGroup>();
            p.moldeBoton = moldeBoton;
            p.fuenteCuerpo = fuenteCuerpo;
            p.fuenteMolde = moldeTexto.font;
            p.materialMolde = moldeTexto.fontSharedMaterial;

            // panel Noche con borde Rosa
            var panel = Hijo(rt, "Panel", new Vector2(0.5f, 0.5f), new Vector2(480, 296), Vector2.zero);
            var img = panel.gameObject.AddComponent<Image>();
            img.color = PaletaUI.Noche;
            var borde = panel.gameObject.AddComponent<Outline>();
            borde.effectColor = PaletaUI.Rosa; borde.effectDistance = new Vector2(2, -2);

            p.titulo = Texto(panel, "Titulo", moldeTitulo, 16, new Vector2(0, 126), new Vector2(460, 24), PaletaUI.Rosa);
            p.subtitulo = Texto(panel, "Subtitulo", moldeTexto, 16, new Vector2(0, 104), new Vector2(460, 20), PaletaUI.Suave);
            p.lugarCarta = Hijo(panel, "Carta", new Vector2(0.5f, 0.5f), new Vector2(120, 160), new Vector2(-160, -8));
            // el texto ocupa todo lo que queda a la derecha de la carta, entre el subtítulo y los botones
            p.texto = Texto(panel, "Texto", moldeTexto, moldeTexto.fontSize, new Vector2(66, -10), new Vector2(316, 184), PaletaUI.Blanco);
            p.texto.alignment = TextAlignmentOptions.Left;
            p.texto.overflowMode = TextOverflowModes.Overflow;
            p.filaBotones = Hijo(panel, "Botones", new Vector2(0.5f, 0.5f), new Vector2(460, 36), new Vector2(0, -126));
            var h = p.filaBotones.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8; h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            p.grupo.alpha = 0; p.grupo.blocksRaycasts = false; p.grupo.interactable = false;
            go.SetActive(false);
            return p;
        }

        static RectTransform Hijo(Transform padre, string nombre, Vector2 ancla, Vector2 tam, Vector2 pos)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            go.layer = padre.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(padre, false);
            rt.anchorMin = rt.anchorMax = ancla;
            rt.sizeDelta = tam;
            rt.anchoredPosition = pos;
            return rt;
        }

        static TMP_Text Texto(Transform padre, string nombre, TMP_Text molde, float tam, Vector2 pos, Vector2 caja, Color color)
        {
            var rt = Hijo(padre, nombre, new Vector2(0.5f, 0.5f), caja, pos);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = molde.font;
            t.fontSharedMaterial = molde.fontSharedMaterial;
            t.fontSize = tam;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>
        /// Muestra la pantalla y espera a que toquen un botón. Devuelve el índice de la opción
        /// (0..n-1). <paramref name="carta"/> se pone en grande en el lado izquierdo y se destruye al cerrar.
        /// </summary>
        public IEnumerator Mostrar(string tituloTexto, string sub, string cuerpo, CardView carta,
            IList<(string texto, Color color)> opciones, Action<int> alElegir)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            titulo.text = tituloTexto;
            subtitulo.text = sub;
            texto.text = cuerpo;
            Ajustar();
            foreach (var c in creados) if (c != null) Destroy(c);
            creados.Clear();
            if (carta != null)
            {
                carta.transform.SetParent(lugarCarta, false);
                var r = (RectTransform)carta.transform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = Vector2.zero;
                carta.transform.localScale = Vector3.one * 2f;
                carta.Mano = null;
                creados.Add(carta.gameObject);
            }
            elegido = -1;
            // Con muchas opciones (los 6 elementos del Cebo + Cancelar) la fila se desborda y el
            // HorizontalLayoutGroup deja de centrar. Se mide el ancho deseado de cada botón y, si no
            // cabe, se escala todo para que entre centrado en el panel, encogiendo la etiqueta.
            var fila = filaBotones.GetComponent<HorizontalLayoutGroup>();
            fila.spacing = opciones.Count > 5 ? 6 : 8;
            float anchoFila = filaBotones.sizeDelta.x;
            var anchos = new float[opciones.Count];
            float totalDeseado = fila.spacing * Mathf.Max(0, opciones.Count - 1);
            for (int i = 0; i < opciones.Count; i++)
            {
                anchos[i] = Mathf.Max(96, 20 + opciones[i].texto.Length * 10);
                totalDeseado += anchos[i];
            }
            float escala = totalDeseado > anchoFila ? anchoFila / totalDeseado : 1f;
            for (int i = 0; i < opciones.Count; i++)
            {
                int k = i;
                var b = Instantiate(moldeBoton, filaBotones);
                b.name = "Opcion" + i;
                b.SetActive(true);
                var rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                float ancho = Mathf.Floor(anchos[i] * escala);
                rt.sizeDelta = new Vector2(ancho, 30);
                var le = b.GetComponent<LayoutElement>();
                if (le != null) { le.preferredWidth = ancho; le.preferredHeight = 30; le.ignoreLayout = false; }
                var t = b.GetComponentInChildren<TMP_Text>();
                if (t != null)
                {
                    t.text = opciones[i].texto;
                    if (escala < 1f) { t.enableAutoSizing = true; t.fontSizeMin = 8; t.fontSizeMax = t.fontSize; }
                }
                var img = b.GetComponent<Image>();
                if (img != null) img.color = opciones[i].color;
                var boton = b.GetComponent<Button>();
                boton.onClick.RemoveAllListeners();
                boton.interactable = true;
                boton.onClick.AddListener(() => elegido = k);
                creados.Add(b);
            }
            grupo.blocksRaycasts = grupo.interactable = true;
            for (float t = 0; t < 0.15f; t += Time.unscaledDeltaTime) { grupo.alpha = t / 0.15f; yield return null; }
            grupo.alpha = 1;
            Ajustes.Vibrar();
            while (elegido < 0) yield return null;
            alElegir?.Invoke(elegido);
            grupo.interactable = false;
            for (float t = 0; t < 0.15f; t += Time.unscaledDeltaTime) { grupo.alpha = 1f - t / 0.15f; yield return null; }
            grupo.alpha = 0;
            grupo.blocksRaycasts = false;
            foreach (var c in creados) if (c != null) Destroy(c);
            creados.Clear();
            gameObject.SetActive(false);
        }

        /// <summary>El cuerpo en el tamaño nítido más grande que quepa en su caja.</summary>
        void Ajustar()
        {
            var caja = texto.rectTransform.rect.size;
            bool Cabe(TMP_FontAsset f, Material m, float tam, float interlineado)
            {
                texto.font = f;
                texto.fontSharedMaterial = m;
                texto.fontSize = tam;
                texto.lineSpacing = interlineado;
                var pref = texto.GetPreferredValues(texto.text, caja.x, 0);
                return pref.y <= caja.y;
            }
            if (fuenteCuerpo != null)
            {
                foreach (float t in TamanosVT323)
                    if (Cabe(fuenteCuerpo, fuenteCuerpo.material, t, 0)) return;
                if (Cabe(fuenteCuerpo, fuenteCuerpo.material, 25, -16)) return;
            }
            foreach (float t in TamanosMolde)
                if (Cabe(fuenteMolde, materialMolde, t, 0)) return;
        }
    }
}