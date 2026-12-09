using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace RiftDeck.UI
{
    /// <summary>
    /// Ficha de un jugador en la barra superior: retrato, nombre, vida en corazones y
    /// puntos. Los dos jugadores se ven siempre; el que juega lleva borde Oro y el otro
    /// queda un poco apagado.
    /// </summary>
    public class PlayerHUD : MonoBehaviour
    {
        static readonly CultureInfo Colombia = CultureInfo.GetCultureInfo("es-CO");

        [SerializeField] TMP_Text nombre;
        [SerializeField] TMP_Text puntos;
        [SerializeField] UnityEngine.UI.Image[] corazones;
        [SerializeField] Sprite corazonLleno;
        [SerializeField] Sprite corazonVacio;
        [SerializeField] UnityEngine.UI.Image marcoActivo;
        [SerializeField] CanvasGroup grupo;
        [Tooltip("Una gema por aumento elegido, del color de su calidad")]
        [SerializeField] UnityEngine.UI.Image[] aumentos;
        [SerializeField] Material prismatico;

        public void Mostrar(int jugador, int vida, int puntosActuales, bool activo) =>
            Mostrar(jugador, vida, 3, puntosActuales, activo, null);

        /// <summary>
        /// Vida en número (los 3 corazones son tercios de la vida máxima) y una línea extra con
        /// el estado de su bicho (vida y turno), para meter presión al rival.
        /// </summary>
        public void Mostrar(int jugador, int vida, int vidaMaxima, int puntosActuales, bool activo, string extra)
        {
            nombre.text = $"{Ajustes.NombreCorto(jugador)} · {(activo ? "juega" : "espera")}";
            nombre.color = PaletaUI.DeJugador(jugador);
            if (vidaMaxima > 3) nombre.text = $"{Ajustes.NombreCorto(jugador)} · {vida} PV";
            puntos.text = puntosActuales.ToString("N0", Colombia);
            if (!string.IsNullOrEmpty(extra) && textoExtra == null) CrearExtra();
            if (textoExtra != null) textoExtra.text = extra ?? "";
            // vidaMaxima 0 = sin vida (Combate: el bicho quita puntos, no vida): no hay corazones
            int llenos = vidaMaxima > 3 ? Mathf.CeilToInt(3f * Mathf.Max(0, vida) / vidaMaxima) : vida;
            for (int i = 0; i < corazones.Length; i++)
            {
                corazones[i].gameObject.SetActive(vidaMaxima > 0);
                corazones[i].sprite = i < llenos ? corazonLleno : corazonVacio;
            }
            marcoActivo.enabled = activo;
            grupo.alpha = activo ? 1f : 0.72f;
        }

        TMP_Text textoExtra;

        /// <summary>Línea chica al lado de los corazones (vida del bicho y sabotajes boca abajo).</summary>
        void CrearExtra()
        {
            var go = Instantiate(nombre.gameObject, nombre.transform.parent);
            go.name = "Extra";
            textoExtra = go.GetComponent<TMP_Text>();
            var r = (RectTransform)go.transform;
            var n = (RectTransform)nombre.transform;
            float lado = n.anchorMin.x > 0.5f ? -1f : 1f;
            // debajo de la ficha, al lado de las gemas de aumentos
            r.anchoredPosition = new Vector2(lado * 62f, -31f);
            r.sizeDelta = new Vector2(130f, 8f);
            textoExtra.color = new Color32(0xC9, 0xC1, 0xFF, 0xFF);
            textoExtra.richText = true;
        }

        public void MostrarAumentos(IReadOnlyList<DatosAumento> elegidos)
        {
            for (int i = 0; i < aumentos.Length; i++)
            {
                bool hay = i < elegidos.Count;
                aumentos[i].color = hay ? DatosAumento.ColorDe(elegidos[i].calidad) : PaletaUI.Hueco;
                aumentos[i].material = hay && elegidos[i].calidad == CalidadAumento.Prismatico ? prismatico : null;
            }
        }
    }
}
