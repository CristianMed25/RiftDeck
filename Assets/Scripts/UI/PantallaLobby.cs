using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RiftDeck.UI
{
    /// <summary>
    /// Escena Lobby (pantalla 5 del mockup), en versión local: "Preparación del duelo".
    /// Muestra a J1 contra J2, la semilla compartida y el primer enemigo con sus
    /// debilidades, y cuenta 3, 2, 1 antes de abrir el combate.
    /// </summary>
    public class PantallaLobby : MonoBehaviour
    {
        const int Cuenta = 3;

        [SerializeField] TMP_Text modo;
        [SerializeField] TMP_Text nombreJ1;
        [SerializeField] TMP_Text nombreJ2;
        [SerializeField] GameObject[] listos;
        [SerializeField] TMP_Text semilla;
        [Tooltip("Obsoleto: el primer enemigo sale de la secuencia del modo")]
        [SerializeField] DatosEnemigo[] primeros;
        [SerializeField] SecuenciaEnemigos secuenciaRapida;
        [SerializeField] SecuenciaEnemigos secuenciaEscala;
        [SerializeField] TiposDano tipos;
        [SerializeField] UnityEngine.UI.Image enemigo;
        [SerializeField] TMP_Text nombreEnemigo;
        [Tooltip("Hasta 2 celdas: la debilidad y la resistencia del primer enemigo")]
        [SerializeField] UnityEngine.UI.Image[] iconos;
        [SerializeField] TMP_Text[] etiquetas;
        [SerializeField] TMP_Text numero;
        [SerializeField] TMP_Text consejo;
        [SerializeField] string escenaCombate = "Combate";

        static readonly string[] Consejos =
        {
            "Consejo: guarda reserva de maná para el élite.",
            "Consejo: toca ? para ver qué resiste el enemigo.",
            "Consejo: el Caballero se levanta una vez. Guarda daño.",
            "Consejo: 3 arcanos de la misma familia forman un trío.",
        };

        void Start()
        {
            bool online = RiftDeck.Red.SesionOnline.Activa;
            if (online)
            {
                // Semilla y pisos los trae la sesión (ya acordados con el rival).
                ModoPartida.Jugadores = ModoJugadores.EnLinea;
                ModoPartida.Rondas = RiftDeck.Red.SesionOnline.Rondas;
                ModoPartida.Semilla = RiftDeck.Red.SesionOnline.Semilla;
            }
            else
            {
                ModoPartida.Semilla = Random.Range(1, 0xFFFFFF);
            }

            string pisos = ModoPartida.Rapida ? "PARTIDA RÁPIDA · 1 ENEMIGO" : $"ESCALA · {ModoPartida.PisosEscala} PISOS";
            modo.text = online ? pisos.Replace("PARTIDA RÁPIDA", "RÁPIDA ONLINE").Replace("ESCALA ·", "ESCALA ONLINE ·") : pisos;
            nombreJ1.text = (online ? RiftDeck.Red.SesionOnline.NombreJ1 : Ajustes.NombreCorto(1)).ToUpperInvariant();
            nombreJ2.text = online ? RiftDeck.Red.SesionOnline.NombreJ2.ToUpperInvariant()
                : ModoPartida.Solo ? "SIN RIVAL" : Ajustes.NombreCorto(2).ToUpperInvariant();
            if (ModoPartida.Solo && !online) nombreJ2.color = PaletaUI.Suave;

            semilla.text = ModoPartida.Codigo(ModoPartida.Semilla);
            var rng = new System.Random(ModoPartida.Semilla);
            // el mismo que sale en el piso 1 del combate (no fija el de toda la partida)
            var secuencia = ModoPartida.Rapida ? secuenciaRapida : secuenciaEscala;
            var primero = secuencia != null ? secuencia.Enemigo(0) : primeros[rng.Next(primeros.Length)];
            MostrarEnemigo(primero);
            consejo.text = Consejos[rng.Next(Consejos.Length)];

            StartCoroutine(Contar());
        }

        void MostrarEnemigo(DatosEnemigo e)
        {
            var sprite = e.clips[0].cuadros[0];
            enemigo.sprite = sprite;
            // entero y que quepa en 40 px de alto
            int escala = Mathf.Max(1, Mathf.FloorToInt(40f / sprite.rect.height));
            enemigo.rectTransform.sizeDelta = sprite.rect.size * escala;
            nombreEnemigo.text = e.nombre;

            int k = 0;
            // primero la mayor debilidad, después la mayor resistencia
            var lista = new System.Collections.Generic.List<DatosEnemigo.Resistencia>(e.resistencias);
            lista.RemoveAll(r => r.porcentaje == 0);
            lista.Sort((a, b) => a.porcentaje.CompareTo(b.porcentaje));
            if (lista.Count > 2) lista = new System.Collections.Generic.List<DatosEnemigo.Resistencia> { lista[0], lista[lista.Count - 1] };
            foreach (var r in lista)
            {
                if (k >= iconos.Length) continue;
                var t = tipos.Buscar(r.tipo);
                iconos[k].sprite = t != null ? t.icono : null;
                etiquetas[k].text = r.porcentaje < 0 ? "DÉBIL" : r.porcentaje >= 100 ? "INMUNE" : "RES";
                etiquetas[k].color = r.porcentaje < 0 ? PaletaUI.Menta : PaletaUI.Rosa;
                k++;
            }
            for (int i = k; i < iconos.Length; i++) iconos[i].transform.parent.gameObject.SetActive(false);
        }

        IEnumerator Contar()
        {
            // los LISTO aparecen uno tras otro
            foreach (var l in listos) l.SetActive(false);
            for (int i = 0; i < listos.Length; i++)
            {
                var l = listos[i];
                if (ModoPartida.Solo && i > 0) continue;
                yield return new WaitForSeconds(0.35f);
                l.SetActive(true);
            }
            for (int n = Cuenta; n > 0; n--)
            {
                numero.text = n.ToString();
                // salta: 40 px y baja a 32 (múltiplos de 8, nítido)
                numero.fontSize = 40;
                yield return new WaitForSeconds(0.08f);
                numero.fontSize = 32;
                yield return new WaitForSeconds(0.92f);
            }

            // Online: ambos teléfonos arrancan el combate en el mismo instante de red.
            if (RiftDeck.Red.SesionOnline.Activa) yield return SincronizarArranque();

            SceneManager.LoadScene(escenaCombate);
        }

        /// <summary>
        /// La autoridad fija un instante de arranque sobre el reloj sincronizado de red y ambos
        /// esperan a alcanzarlo, para que el combate empiece a la vez. Si algo falla, un tope de
        /// 5 s evita quedarse colgado.
        /// </summary>
        IEnumerator SincronizarArranque()
        {
            var red = RiftDeck.Red.ServicioRedFirebase.Obtener();
            if (red.EsAutoridad && red.TiempoInicioPartida <= 0)
                red.FijarInicioPartida(red.TiempoRed + 1.0);

            float tope = 5f;
            while ((red.TiempoInicioPartida <= 0 || red.TiempoRed < red.TiempoInicioPartida) && tope > 0f)
            {
                tope -= Time.deltaTime;
                yield return null;
            }
        }
    }
}
