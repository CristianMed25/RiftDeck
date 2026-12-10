using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RiftDeck.UI
{
    /// <summary>
    /// Construye interfaces por código con el MISMO estilo pixel-art del juego: lienzo a
    /// 640x360 (Expand), fondo de sprite, botones de sprite 9-slice con sombra Tinta (2,-2)
    /// y respuesta <see cref="BotonPixel"/>, y títulos con sombra de color duplicada.
    /// Las fuentes y sprites se pasan como parámetros (los assets reales del juego); si faltan,
    /// cae a un render funcional con color sólido y la fuente por defecto de TMP.
    /// </summary>
    public static class FabricaUI
    {
        /// <summary>Resolución de referencia del juego (pixel-art landscape).</summary>
        static readonly Vector2 Referencia = new Vector2(640, 360);
        static readonly Vector2 SombraBoton = new Vector2(2, -2);

        public static Canvas Lienzo(string nombre, int orden = 0)
        {
            var go = new GameObject(nombre, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = orden;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Referencia;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            // Igual que las escenas del juego: 16 (= PPU de los sprites), si no el borde
            // 9-slice de boton.png/panel.png se dibuja ~6x más grueso (el default es 100).
            scaler.referencePixelsPerUnit = 16;

            go.AddComponent<GraphicRaycaster>();
            AsegurarEventSystem();
            return canvas;
        }

        /// <summary>Crea un EventSystem si no hay; UIInputModuleBootstrap le pone el módulo de Input System.</summary>
        public static void AsegurarEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem));
        }

        /// <summary>Fondo a pantalla completa: sprite del juego (800x360, sangra el 16:9) o color sólido.</summary>
        public static Image Fondo(Transform padre, Sprite sprite, Color colorSiFalta)
        {
            var go = new GameObject("Fondo", typeof(RectTransform));
            go.transform.SetParent(padre, false);
            var rt = (RectTransform)go.transform;
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;

            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Simple;
                img.color = Color.white;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(800, 360);
            }
            else
            {
                img.color = colorSiFalta;
                Estirar(rt);
            }
            return img;
        }

        public static TMP_Text Texto(Transform padre, string texto, TMP_FontAsset fuente, float tamano, Color color,
            Vector2 ancla, Vector2 posicion, Vector2 tamanoRect,
            TextAlignmentOptions alineacion = TextAlignmentOptions.Center, FontStyles estilo = FontStyles.Normal)
        {
            var go = new GameObject("Texto", typeof(RectTransform));
            go.transform.SetParent(padre, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = ancla;
            rt.anchoredPosition = posicion;
            rt.sizeDelta = tamanoRect;

            var t = go.AddComponent<TextMeshProUGUI>();
            if (fuente != null) t.font = fuente;
            t.text = texto;
            t.fontSize = tamano;
            t.color = color;
            t.alignment = alineacion;
            t.fontStyle = estilo;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Título con la sombra de color duplicada detrás (idioma de los títulos del juego).</summary>
        public static TMP_Text Titulo(Transform padre, string texto, TMP_FontAsset fuente, float tamano,
            Color frente, Color sombra, Vector2 ancla, Vector2 posicion, Vector2 tamanoRect)
        {
            Texto(padre, texto, fuente, tamano, sombra, ancla, posicion + new Vector2(2, -2), tamanoRect);
            return Texto(padre, texto, fuente, tamano, frente, ancla, posicion, tamanoRect);
        }

        public static Button Boton(Transform padre, string etiqueta, Sprite sprite, TMP_FontAsset fuente,
            Color colorFondo, Color colorTexto, Vector2 ancla, Vector2 posicion, Vector2 tamanoRect)
        {
            var go = new GameObject("Boton_" + etiqueta, typeof(RectTransform));
            go.transform.SetParent(padre, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = ancla;
            rt.anchoredPosition = posicion;
            rt.sizeDelta = tamanoRect;

            var img = go.AddComponent<Image>();
            img.color = colorFondo;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }

            var boton = go.AddComponent<Button>();
            boton.targetGraphic = img;
            var cb = boton.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.55f, 0.55f, 0.6f, 1f);
            boton.colors = cb;

            // Sombra + respuesta de pulsación (añadir Shadow ANTES que BotonPixel, que la lee en Awake).
            var sombra = go.AddComponent<Shadow>();
            sombra.effectColor = PaletaUI.Tinta;
            sombra.effectDistance = SombraBoton;
            go.AddComponent<BotonPixel>();

            var label = Texto(rt, etiqueta, fuente, 16, colorTexto, new Vector2(0.5f, 0.5f), new Vector2(0, -1), Vector2.zero,
                TextAlignmentOptions.Center, FontStyles.UpperCase);
            var lrt = (RectTransform)label.transform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            return boton;
        }

        /// <summary>Campo de texto de una línea con el estilo del juego (sprite 9-slice + fuente pixel).
        /// En Android abre el teclado táctil al tocarlo. <paramref name="limite"/> 0 = sin límite.</summary>
        public static TMP_InputField CampoTexto(Transform padre, string valorInicial, string marcador,
            Sprite sprite, TMP_FontAsset fuente, Color colorFondo, Color colorTexto,
            Vector2 ancla, Vector2 posicion, Vector2 tamanoRect, int limite = 0)
        {
            var go = new GameObject("Campo", typeof(RectTransform));
            go.transform.SetParent(padre, false);
            go.SetActive(false); // configurar antes de que el InputField arranque (evita avisos de init)
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = ancla;
            rt.anchoredPosition = posicion;
            rt.sizeDelta = tamanoRect;

            var img = go.AddComponent<Image>();
            img.color = colorFondo;
            if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }

            // Viewport con recorte y un poco de padding lateral.
            var area = new GameObject("Area", typeof(RectTransform), typeof(RectMask2D));
            area.transform.SetParent(rt, false);
            var art = (RectTransform)area.transform;
            art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one;
            art.offsetMin = new Vector2(12, 4); art.offsetMax = new Vector2(-12, -4);

            var marca = Texto(art, marcador, fuente, 20,
                new Color(colorTexto.r, colorTexto.g, colorTexto.b, 0.45f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Estirar((RectTransform)marca.transform);
            var txt = Texto(art, string.Empty, fuente, 20, colorTexto,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Estirar((RectTransform)txt.transform);

            var campo = go.AddComponent<TMP_InputField>();
            campo.textViewport = art;
            campo.textComponent = txt;
            campo.placeholder = marca;
            campo.targetGraphic = img;
            campo.lineType = TMP_InputField.LineType.SingleLine;
            campo.characterLimit = limite;
            campo.text = valorInicial ?? string.Empty;
            go.SetActive(true);
            return campo;
        }

        static void Estirar(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
