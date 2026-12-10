using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using RiftDeck.Monetizacion;

namespace RiftDeck.UI
{
    /// <summary>
    /// Lo que deja la partida para la pantalla de resultados: los puntos de cada jugador
    /// en cada ronda. El integrante 3 lo llenará desde su controlador de partida.
    /// </summary>
    public static class ResultadoPartida
    {
        public const int OroPorPartida = 60;

        public static int[] PuntosJ1 { get; private set; }
        public static int[] PuntosJ2 { get; private set; }
        /// <summary>Si ya se sumó el oro de esta partida (para no darlo dos veces).</summary>
        public static bool OroCobrado { get; private set; }
        public static bool OroDuplicado { get; private set; }

        public static bool HayPartida => PuntosJ1 != null;
        /// <summary>En línea gana quien llega primero al final, no quien suma más (0 = por puntos).</summary>
        public static int Ganador { get; set; }

        public static void Guardar(int[] puntosJ1, int[] puntosJ2)
        {
            PuntosJ1 = (int[])puntosJ1.Clone();
            PuntosJ2 = (int[])puntosJ2.Clone();
            Ganador = 0;
            OroCobrado = false;
            OroDuplicado = false;
        }

        public static void CobrarOro()
        {
            if (OroCobrado) return;
            OroCobrado = true;
            Inventario.GanarOro(OroPorPartida);
            // una sola vez por partida, como el oro
            int a = 0, b = 0;
            foreach (int p in PuntosJ1) a += p;
            foreach (int p in PuntosJ2) b += p;
            // en Solo no hay a quién ganarle: no cuenta como partida ganada ni perdida
            if (ModoPartida.Solo) Estadisticas.RegistrarSolo(a);
            else Estadisticas.RegistrarPartida(a, b);
        }

        /// <summary>Otorga una sola vez la segunda recompensa de la partida.</summary>
        public static bool DuplicarOro()
        {
            if (!HayPartida || OroDuplicado) return false;
            OroDuplicado = true;
            Inventario.GanarOro(OroPorPartida);
            return true;
        }
    }

    /// <summary>
    /// Escena Resultados: título, quién gana, oro ganado, el Bufón celebrando y la tabla
    /// de rondas (J1 contra J2). REVANCHA vuelve a Combate y MENÚ a la escena Menu.
    /// Sin partida (al abrir la escena sola en el editor) muestra datos de ejemplo.
    /// </summary>
    public class PantallaResultados : MonoBehaviour
    {
        static readonly CultureInfo Colombia = CultureInfo.GetCultureInfo("es-CO");

        [SerializeField] TMP_Text[] titulo;
        [SerializeField] TMP_Text ganador;
        [SerializeField] TMP_Text oro;
        [SerializeField] TMP_Text nombreJ1;
        [SerializeField] TMP_Text nombreJ2;
        [SerializeField] TMP_Text marcador;
        [SerializeField] RectTransform botonesNavegacion;
        [Header("Recompensa de oro")]
        [SerializeField] UnityEngine.UI.Button botonDuplicarOro;
        [SerializeField] TMP_Text textoBotonDuplicar;
        [Tooltip("Una fila por ronda y la última para el total")]
        [SerializeField] FilaRonda[] filas;
        [SerializeField] GameObject[] chispas;
        bool recompensaDuplicada;
        EstadoAnuncioRecompensado? estadoAnuncioRecompensado;
        MonetizacionManager monetizacion;

        [System.Serializable]
        public class FilaRonda
        {
            public TMP_Text etiqueta, puntosJ1, quien, puntosJ2;
        }

        /// <summary>
        /// En línea no hay revancha en la misma sala (repetiría la partida anterior): el botón
        /// busca un rival nuevo. Al salir de Resultados se cierra la sala.
        /// </summary>
        void PrepararEnLinea()
        {
            if (ModoPartida.Jugadores != ModoJugadores.EnLinea || !RiftDeck.Red.SesionOnline.Activa) return;
            foreach (var b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b.name != "Revancha") continue;
                var ir = b.GetComponent<IrAEscena>();
                if (ir != null) Destroy(ir);
                b.onClick.RemoveAllListeners();
                b.onClick.AddListener(() => UnityEngine.SceneManagement.SceneManager.LoadScene("Buscar"));
                var t = b.GetComponentInChildren<TMP_Text>(true);
                if (t != null) t.text = "Otro rival";
            }
        }

        void OnDestroy()
        {
            if (ModoPartida.Jugadores == ModoJugadores.EnLinea && RiftDeck.Red.SesionOnline.Activa)
                RiftDeck.Red.ServicioRedFirebase.Obtener().Cancelar();
        }

        void Start()
        {
            PrepararEnLinea();
            ConectarMonetizacion();
            recompensaDuplicada = ResultadoPartida.OroDuplicado;
            var j1 = ResultadoPartida.HayPartida ? ResultadoPartida.PuntosJ1 : new[] { 2410, 2520, 3100, 3480 };
            var j2 = ResultadoPartida.HayPartida ? ResultadoPartida.PuntosJ2 : new[] { 2180, 2600, 2870, 3050 };
            if (ResultadoPartida.HayPartida) ResultadoPartida.CobrarOro();

            OrganizarTabla(Mathf.Min(filas.Length - 1, Mathf.Max(j1.Length, j2.Length)));
            int rondasJ1 = 0, rondasJ2 = 0, totalJ1 = 0, totalJ2 = 0;
            for (int i = 0; i < filas.Length; i++)
            {
                bool esTotal = i == filas.Length - 1;
                int a, b;
                if (esTotal) { a = totalJ1; b = totalJ2; }
                else if (i < j1.Length) { a = j1[i]; b = j2[i]; totalJ1 += a; totalJ2 += b; }
                else { filas[i].etiqueta.transform.parent.gameObject.SetActive(false); continue; }
                if (!esTotal && a != b) { if (a > b) rondasJ1++; else rondasJ2++; }
                MostrarFila(filas[i], esTotal ? "TOTAL" : $"RONDA {i + 1}", a, b);
            }

            nombreJ1.text = Ajustes.NombreCorto(1).ToUpperInvariant();
            nombreJ2.text = Ajustes.NombreCorto(2).ToUpperInvariant();
            marcador.text = $"{rondasJ1}–{rondasJ2}";

            // gana el que hizo más puntos en total; las rondas son el desglose
            int quien = totalJ1 == totalJ2 ? 0 : totalJ1 > totalJ2 ? 1 : 2;
            if (ResultadoPartida.HayPartida && ResultadoPartida.Ganador > 0) quien = ResultadoPartida.Ganador;
            foreach (var t in titulo) t.text = quien == 0 ? "¡EMPATE!" : "¡VICTORIA!";
            ganador.text = quien == 0 ? "Nadie se rinde" : "Gana " + Ajustes.Nombre(quien);
            ganador.color = quien == 0 ? PaletaUI.Oro : PaletaUI.DeJugador(quien);
            oro.text = "+" + ResultadoPartida.OroPorPartida;

            if (ModoPartida.Solo && ResultadoPartida.HayPartida)
            {
                foreach (var t in titulo) t.text = "¡BIEN HECHO!";
                ganador.text = $"{Ajustes.Nombre(1)}: {totalJ1.ToString("N0", Colombia)} puntos";
                ganador.color = PaletaUI.DeJugador(1);
                nombreJ2.text = "";
                marcador.text = "";
                // el lema de la escena es de duelo ("Mismas cartas. Mejores decisiones.")
                foreach (var t in GetComponentsInChildren<TMP_Text>(true))
                    if (t.text.StartsWith("Mismas cartas")) t.text = $"Tu récord: {Estadisticas.Record(1).ToString("N0", Colombia)}";
                foreach (var f in filas) { f.puntosJ2.text = "–"; f.puntosJ2.color = PaletaUI.Suave; f.quien.text = ""; f.puntosJ1.color = PaletaUI.Oro; }
            }

            ActualizarBotonDuplicarOro();
            StartCoroutine(Parpadear());
        }

        void OrganizarTabla(int rondasVisibles)
        {
            if (filas == null || filas.Length < 2 || filas[0].etiqueta == null
                || filas[1].etiqueta == null || filas[filas.Length - 1].etiqueta == null)
            {
                Debug.LogError("PantallaResultados: las filas de la tabla no están asignadas correctamente.", this);
                return;
            }

            var primeraFila = filas[0].etiqueta.transform.parent as RectTransform;
            var siguienteFila = filas[1].etiqueta.transform.parent as RectTransform;
            var filaTotal = filas[filas.Length - 1].etiqueta.transform.parent as RectTransform;
            var tabla = primeraFila != null ? primeraFila.parent as RectTransform : null;
            if (primeraFila == null || siguienteFila == null || filaTotal == null || tabla == null)
            {
                Debug.LogError("PantallaResultados: no se pudo resolver el layout de la tabla.", this);
                return;
            }

            rondasVisibles = Mathf.Clamp(rondasVisibles, 0, filas.Length - 1);
            float separacion = Mathf.Abs(siguienteFila.anchoredPosition.y - primeraFila.anchoredPosition.y);
            if (separacion <= 0f) separacion = primeraFila.rect.height;

            for (int i = 0; i < filas.Length - 1; i++)
            {
                var fila = filas[i].etiqueta.transform.parent as RectTransform;
                if (fila == null) continue;
                fila.anchoredPosition = new Vector2(
                    fila.anchoredPosition.x,
                    primeraFila.anchoredPosition.y - separacion * i);
            }

            filaTotal.anchoredPosition = new Vector2(
                filaTotal.anchoredPosition.x,
                primeraFila.anchoredPosition.y - separacion * rondasVisibles);
            float altoTabla = Mathf.Abs(filaTotal.anchoredPosition.y)
                + filaTotal.rect.height * 0.5f + 10f;
            tabla.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, altoTabla);

            if (botonesNavegacion != null)
            {
                botonesNavegacion.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, tabla.rect.width);
                botonesNavegacion.anchoredPosition = new Vector2(
                    botonesNavegacion.anchoredPosition.x,
                    tabla.anchoredPosition.y - altoTabla - 12f);
            }
        }

        void OnEnable()
        {
            if (botonDuplicarOro != null)
                botonDuplicarOro.onClick.AddListener(DuplicarOro);
            ConectarMonetizacion();
        }

        void OnDisable()
        {
            if (botonDuplicarOro != null)
                botonDuplicarOro.onClick.RemoveListener(DuplicarOro);
            if (monetizacion != null)
            {
                monetizacion.AlCambiarEstadoAnuncios -= ActualizarBotonDuplicarOro;
                monetizacion.AlCambiarEstadoAnuncioRecompensado -= AlCambiarEstadoAnuncioRecompensado;
            }
            monetizacion = null;
            estadoAnuncioRecompensado = null;
        }

        void ConectarMonetizacion()
        {
            var actual = MonetizacionManager.Instancia;
            if (actual == monetizacion) return;
            if (monetizacion != null)
            {
                monetizacion.AlCambiarEstadoAnuncios -= ActualizarBotonDuplicarOro;
                monetizacion.AlCambiarEstadoAnuncioRecompensado -= AlCambiarEstadoAnuncioRecompensado;
            }
            monetizacion = actual;
            if (monetizacion != null)
            {
                monetizacion.AlCambiarEstadoAnuncios += ActualizarBotonDuplicarOro;
                monetizacion.AlCambiarEstadoAnuncioRecompensado += AlCambiarEstadoAnuncioRecompensado;
            }
        }

        void AlCambiarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado estado)
        {
            estadoAnuncioRecompensado = estado;
            ActualizarBotonDuplicarOro();
        }

        void DuplicarOro()
        {
            if (recompensaDuplicada || !ResultadoPartida.HayPartida)
                return;
            if (monetizacion == null)
            {
                Debug.LogWarning("PantallaResultados: MonetizacionManager no está disponible.", this);
                return;
            }

            monetizacion.MostrarAnuncioParaDuplicar(() =>
            {
                if (recompensaDuplicada || !ResultadoPartida.DuplicarOro())
                    return;

                recompensaDuplicada = true;
                estadoAnuncioRecompensado = null;
                oro.text = $"+{ResultadoPartida.OroPorPartida * 2} ORO (¡x2!)";
                ActualizarBotonDuplicarOro();
            });
        }

        void ActualizarBotonDuplicarOro()
        {
            if (botonDuplicarOro == null) return;

            bool hayPartida = ResultadoPartida.HayPartida;
            bool sinAnuncios = monetizacion != null && monetizacion.SinAnuncios;
            if (sinAnuncios && estadoAnuncioRecompensado == EstadoAnuncioRecompensado.Reintentar)
                estadoAnuncioRecompensado = null;
            bool anuncioEnCurso = estadoAnuncioRecompensado == EstadoAnuncioRecompensado.Cargando
                || estadoAnuncioRecompensado == EstadoAnuncioRecompensado.Mostrando;
            botonDuplicarOro.interactable = hayPartida && !recompensaDuplicada
                && monetizacion != null && !anuncioEnCurso;
            if (textoBotonDuplicar == null) return;

            if (recompensaDuplicada)
                textoBotonDuplicar.text = "ORO DUPLICADO";
            else if (estadoAnuncioRecompensado == EstadoAnuncioRecompensado.Cargando)
                textoBotonDuplicar.text = "CARGANDO ANUNCIO...";
            else if (estadoAnuncioRecompensado == EstadoAnuncioRecompensado.Mostrando)
                textoBotonDuplicar.text = "VIENDO ANUNCIO...";
            else if (estadoAnuncioRecompensado == EstadoAnuncioRecompensado.Reintentar)
                textoBotonDuplicar.text = "REINTENTAR ANUNCIO";
            else if (sinAnuncios)
                textoBotonDuplicar.text = "DUPLICAR (GRATIS)";
            else
                textoBotonDuplicar.text = "DUPLICAR ORO";
        }

        static void MostrarFila(FilaRonda fila, string etiqueta, int a, int b)
        {
            fila.etiqueta.text = etiqueta;
            fila.puntosJ1.text = a.ToString("N0", Colombia);
            fila.puntosJ2.text = b.ToString("N0", Colombia);
            // El marcador central identifica al ganador sin repetir su nombre y saturar la fila.
            fila.puntosJ1.color = a > b ? PaletaUI.Oro : PaletaUI.Blanco;
            fila.puntosJ2.color = b > a ? PaletaUI.Oro : PaletaUI.Blanco;
            int quien = a == b ? 0 : a > b ? 1 : 2;
            fila.quien.text = quien == 0 ? "=" : $"J{quien}";
            fila.quien.color = quien == 0 ? PaletaUI.Suave : PaletaUI.DeJugador(quien);
        }

        IEnumerator Parpadear()
        {
            // las chispas alrededor del Bufón se prenden de a una, en 3 pasos
            for (int paso = 0; ; paso++)
            {
                for (int i = 0; i < chispas.Length; i++) chispas[i].SetActive((i + paso) % 3 != 0);
                yield return new WaitForSecondsRealtime(0.4f);
            }
        }
    }
}
