using UnityEngine;
using UnityEngine.SceneManagement;

namespace RiftDeck.UI
{
    /// <summary>
    /// Escena Modo (pantalla 4 del mockup, local): Escala de 4 pisos o Partida rápida de 1 enemigo.
    /// La elegida lleva marco Oro y la etiqueta ELEGIDO; el botón va a la preparación.
    /// </summary>
    public class PantallaModo : MonoBehaviour
    {
        [System.Serializable]
        public class Opcion
        {
            public UnityEngine.UI.Button boton;
            public GameObject marco;
            public GameObject elegido;
            public int rondas;
        }

        [SerializeField] Opcion[] opciones;
        [SerializeField] UnityEngine.UI.Button continuar;
        [SerializeField] TMPro.TMP_Text textoContinuar;
        [SerializeField] string escenaPreparacion = "Lobby";
        [Tooltip("En línea: primero se busca rival (escena del integrante de red) y después va al Lobby")]
        [SerializeField] string escenaBuscar = "Buscar";

        [System.Serializable]
        public class OpcionJugadores
        {
            public UnityEngine.UI.Button boton;
            public UnityEngine.UI.Image fondo;
            public TMPro.TMP_Text texto;
            public ModoJugadores modo;
        }

        [Header("Jugadores: Solo, Local o En línea")]
        [SerializeField] OpcionJugadores[] jugadores;
        [SerializeField] TMPro.TMP_Text info;

        const string InfoLocal = "Los nombres se cambian en Configuración.";

        void Start()
        {
            foreach (var o in opciones)
            {
                var esta = o;
                o.boton.onClick.AddListener(() => Elegir(esta.rondas));
            }
            if (jugadores != null)
                foreach (var j in jugadores)
                {
                    var esta = j;
                    j.boton.onClick.AddListener(() => ElegirJugadores(esta.modo));
                }
            continuar.onClick.AddListener(() =>
                SceneManager.LoadScene(ModoPartida.Jugadores == ModoJugadores.EnLinea ? escenaBuscar : escenaPreparacion));
            Elegir(ModoPartida.Rondas);
            ElegirJugadores(ModoPartida.Jugadores);
        }

        void ElegirJugadores(ModoJugadores modo)
        {
            ModoPartida.Jugadores = modo;
            // una sesión en línea que quedó de antes no debe colarse en una partida local
            if (modo != ModoJugadores.EnLinea) RiftDeck.Red.SesionOnline.Reset();
            if (jugadores != null)
                foreach (var j in jugadores)
                {
                    bool si = j.modo == modo;
                    j.fondo.color = si ? PaletaUI.Oro : PaletaUI.Noche;
                    j.texto.color = si ? PaletaUI.Tinta : PaletaUI.Blanco;
                }
            if (info != null)
            {
                info.text = modo == ModoJugadores.Solo ? "Tú contra los bichos. Supera tu récord."
                    : modo == ModoJugadores.EnLinea ? "Busca un rival en internet (mismo mazo y semilla)." : InfoLocal;
                info.color = PaletaUI.Suave;
            }
            Elegir(ModoPartida.Rondas);
        }

        void Elegir(int rondas)
        {
            ModoPartida.Rondas = rondas;
            foreach (var o in opciones)
            {
                bool si = o.rondas == rondas;
                o.marco.SetActive(si);
                o.elegido.SetActive(si);
            }
            textoContinuar.text = ModoPartida.Jugadores == ModoJugadores.EnLinea ? "Buscar rival"
                : ModoPartida.Rapida ? "Jugar ya" : ModoPartida.Solo ? "Subir la escala" : "Preparar duelo";
        }
    }
}
