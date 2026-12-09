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

        /// <summary>Crea la pantalla al final del Canvas.</summary>
        public static PantallaSabotaje Crear(Transform canvas, TMP_Text moldeTitulo, TMP_Text moldeTexto, GameObject moldeBoton)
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

            // panel Noche con borde Rosa
            var panel = Hijo(rt, "Panel", new Vector2(0.5f, 0.5f), new Vector2(420, 260), Vector2.zero);
            var img = panel.gameObject.AddComponent<Image>();
            img.color = PaletaUI.Noche;
            var borde = panel.gameObject.AddComponent<Outline>();
            borde.effectColor = PaletaUI.Rosa; borde.effectDistance = new Vector2(2, -2);

            p.titulo = Texto(panel, "Titulo", moldeTitulo, 16, new Vector2(0, 108), new Vector2(400, 24), PaletaUI.Rosa);
            p.subtitulo = Texto(panel, "Subtitulo", moldeTexto, moldeTexto.fontSize, new Vector2(0, 84), new Vector2(400, 20), PaletaUI.Suave);
            p.lugarCarta = Hijo(panel, "Carta", new Vector2(0.5f, 0.5f), new Vector2(120, 140), new Vector2(-120, -6));
            p.texto = Texto(panel, "Texto", moldeTexto, moldeTexto.fontSize, new Vector2(70, 4), new Vector2(250, 140), PaletaUI.Blanco);
            p.texto.alignment = TextAlignmentOptions.TopLeft;
            p.filaBotones = Hijo(panel, "Botones", new Vector2(0.5f, 0.5f), new Vector2(400, 36), new Vector2(0, -104));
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
            for (int i = 0; i < opciones.Count; i++)
            {
                int k = i;
                var b = Instantiate(moldeBoton, filaBotones);
                b.name = "Opcion" + i;
                b.SetActive(true);
                var rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(Mathf.Max(96, 20 + opciones[i].texto.Length * 10), 30);
                var le = b.GetComponent<LayoutElement>();
                if (le != null) { le.preferredWidth = rt.sizeDelta.x; le.preferredHeight = 30; le.ignoreLayout = false; }
                var t = b.GetComponentInChildren<TMP_Text>();
                if (t != null) t.text = opciones[i].texto;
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
    }
}
