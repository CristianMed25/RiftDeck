using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using TMPro;
using RiftDeck.Combate.Motor;
using RiftDeck.Partida;
using RiftDeck.UI;

namespace RiftDeck.Combate
{
    /// <summary>
    /// Combate de RiftDeck (PLAN_COMBATE §1): carrera local en la que cada jugador pelea contra
    /// su propia copia del bicho del piso. En su turno juega la zona cuantas veces quiera
    /// mientras le alcance el maná; al PASAR, actúa su bicho y le toca al otro (si el otro ya
    /// terminó su piso, sigue el mismo). El piso termina cuando los dos terminaron (bicho muerto,
    /// sin turnos); entonces sigue el próximo piso o Resultados.
    /// El daño lo calcula <see cref="MotorDano"/> (§4.2); esta clase solo traduce y anima.
    /// Partes: Estados (efectos, enemigo, Caballero) y Sabotaje (Fase 11).
    /// </summary>
    [DisallowMultipleComponent]
    public partial class ControladorCombate : MonoBehaviour
    {
        // §1.2 (provisionales)
        static readonly int[] BonoMatar = { 40, 80, 120, 200 };
        const int BonoPorTurnoSobrante = 10;
        const int BonoReaccion = 5, BonoDebilidad = 3, BonoCadenaLarga = 10;
        const float Overkill = 0.25f;

        [SerializeField] ManoCartas manoCartas;
        [SerializeField] ControladorTurnos controladorTurnos;
        [SerializeField] EnemyPanel panelEnemigo;
        [SerializeField] CartasEspeciales efectosAtaque;
        [SerializeField] TiposDano tiposDano;
        [SerializeField] PlayerHUD hudJugador1;
        [SerializeField] PlayerHUD hudJugador2;
        [SerializeField] ManaBar barraMana;
        [SerializeField] MazoInicializador mazoInicializador;
        [SerializeField, Min(1)] int tamanoMano = 5;
        [SerializeField] UnityEngine.UI.Button botonJugar;
        [SerializeField] UnityEngine.UI.Button botonSaltarTurno;
        [SerializeField] TMP_Text textoAviso;
        [SerializeField] TMP_Text textoRonda;
        [SerializeField] ControladorFinPartida controladorFinPartida;
        [SerializeField, Min(0.1f)] float duracionAviso = 2f;
        [SerializeField] UnityEvent<int> puntuacionActualizada;
        [SerializeField] UnityEvent uiRefrescada;

        [Header("Pisos")]
        [SerializeField] SecuenciaEnemigos secuenciaRapida;
        [SerializeField] SecuenciaEnemigos secuenciaEscala;
        [Header("Estados (por id)")]
        [SerializeField] DatosEstado[] catalogoEstados;
        [Header("HUD (si faltan, se buscan por nombre)")]
        [SerializeField] PasaDispositivo pasaDispositivo;
        [SerializeField] TMP_Text textoTurno;
        [SerializeField] TMP_Text textoMazo;
        [SerializeField] UnityEngine.UI.Image[] casillasPiso;
        [SerializeField] CanvasGroup avisoGrande;
        [SerializeField] TMP_Text avisoTexto;
        [SerializeField] TMP_Text avisoJugador;
        [SerializeField] TMP_Text textoPista;

        readonly Enfrentamiento[] peleas = new Enfrentamiento[2];
        readonly CatalogoElementos catalogo = CatalogoElementos.Nucleo();
        readonly ParametrosDano parametros = new ParametrosDano();
        SecuenciaEnemigos secuencia;
        GestorPartida partida;
        int piso;
        bool ocupado;
        Coroutine avisoEnCurso;
        /// <summary>Cartas de la mano marcadas por Penitencia (vuelven al pasar).</summary>
        readonly HashSet<CardView> marcadas = new HashSet<CardView>();

        int Activo => partida != null ? partida.JugadorActivo : 1;
        Enfrentamiento Actual => peleas[Activo - 1];
        Enfrentamiento Rival => peleas[2 - Activo];

        // ---------------------------------------------------------------- arranque

        void Awake()
        {
            if (controladorFinPartida == null) controladorFinPartida = GetComponent<ControladorFinPartida>();
            var canvas = GameObject.Find("Canvas");
            if (canvas != null)
            {
                var t = canvas.transform;
                if (pasaDispositivo == null) pasaDispositivo = t.GetComponentInChildren<PasaDispositivo>(true);
                if (textoTurno == null) textoTurno = Buscar<TMP_Text>(t, "AreaSegura/Ronda/Turno");
                if (textoMazo == null) textoMazo = Buscar<TMP_Text>(t, "AreaSegura/Mazo/Cantidad");
                if (avisoGrande == null) avisoGrande = Buscar<CanvasGroup>(t, "AvisoTurno");
                if (avisoTexto == null) avisoTexto = Buscar<TMP_Text>(t, "AvisoTurno/Texto");
                if (avisoJugador == null) avisoJugador = Buscar<TMP_Text>(t, "AvisoTurno/Jugador");
                if (textoPista == null) textoPista = Buscar<TMP_Text>(t, "AreaSegura/Jugada/Pista");
                if (casillasPiso == null || casillasPiso.Length == 0)
                {
                    var cps = t.Find("AreaSegura/Ronda/Checkpoints");
                    if (cps != null)
                    {
                        var l = new List<UnityEngine.UI.Image>();
                        foreach (Transform h in cps) if (h.TryGetComponent<UnityEngine.UI.Image>(out var im)) l.Add(im);
                        casillasPiso = l.ToArray();
                    }
                }
            }
            if (avisoGrande != null) { avisoGrande.alpha = 0; avisoGrande.blocksRaycasts = false; }
        }

        static T Buscar<T>(Transform raiz, string ruta) where T : Component
        {
            var x = raiz.Find(ruta);
            return x != null ? x.GetComponent<T>() : null;
        }

        void Start()
        {
            IniciarRed();
            Time.timeScale = Ajustes.Velocidad;
            partida = controladorTurnos != null ? controladorTurnos.Partida : null;
            if (partida == null)
            {
                partida = new GestorPartida(ModoPartida.Rondas);
                partida.IniciarPartida();
                controladorFinPartida?.Inicializar(partida);
            }
            secuencia = ModoPartida.Rapida ? secuenciaRapida : secuenciaEscala;
            if (secuencia == null || secuencia.Pisos == 0)
            {
                Debug.LogError("ControladorCombate: falta la SecuenciaEnemigos del modo.", this);
                return;
            }

            if (ModoPartida.Semilla == 0) ModoPartida.Semilla = UnityEngine.Random.Range(1, 0xFFFFFF);
            for (int j = 1; j <= 2; j++)
            {
                // misma semilla de mazo para los dos: el mismo orden de robo hasta que jueguen distinto
                var e = peleas[j - 1] = new Enfrentamiento(j, ModoPartida.Flujo("azar"), ModoPartida.Flujo("mazo"));
                ArmarMazo(e);
            }

            manoCartas.Tipos = tiposDano;
            manoCartas.Descripcion = Describir;
            if (panelEnemigo != null) panelEnemigo.Efectos = efectosAtaque;
            ConfigurarEfectoCosmetico();
            if (pantallaAumentos == null) pantallaAumentos = FindAnyObjectByType<PantallaAumentos>(FindObjectsInactive.Include);
            StartCoroutine(Inicio());
        }

        void ConfigurarEfectoCosmetico()
        {
            if (panelEnemigo == null) return;

            string id = Inventario.Equipado(CategoriaCosmetico.Efecto);
            if (string.IsNullOrEmpty(id)) return;

            var cosmetico = CatalogoCosmeticos.Resolver(CategoriaCosmetico.Efecto, id);
            if (cosmetico == null) return;
            if (cosmetico.cuadros == null || cosmetico.cuadros.Length == 0)
            {
                Debug.LogError($"ControladorCombate: el efecto equipado '{id}' no tiene cuadros de animación.", this);
                return;
            }
            foreach (var cuadro in cosmetico.cuadros)
                if (cuadro == null)
                {
                    Debug.LogError($"ControladorCombate: el efecto equipado '{id}' tiene un cuadro vacío.", this);
                    return;
                }

            panelEnemigo.EfectoCosmetico = cosmetico.cuadros;
        }

        /// <summary>En Partida rápida la única oferta de aumento sale antes del primer enemigo.</summary>
        IEnumerator Inicio()
        {
            if (ModoPartida.Rapida) { ocupado = true; yield return OfrecerAumento(0); }
            yield return EmpezarPiso(0);
        }

        void OnDestroy()
        {
            Time.timeScale = 1;
            CerrarRed();
        }

        void OnEnable()
        {
            if (manoCartas != null) { manoCartas.PidioElegir += AlElegirCarta; manoCartas.PidioDevolver += AlDevolverCarta; }
            if (botonJugar != null) botonJugar.onClick.AddListener(AlJugar);
            if (botonSaltarTurno != null) botonSaltarTurno.onClick.AddListener(SaltarTurno);
        }

        void OnDisable()
        {
            if (manoCartas != null) { manoCartas.PidioElegir -= AlElegirCarta; manoCartas.PidioDevolver -= AlDevolverCarta; }
            if (botonJugar != null) botonJugar.onClick.RemoveListener(AlJugar);
            if (botonSaltarTurno != null) botonSaltarTurno.onClick.RemoveListener(SaltarTurno);
        }

        /// <summary>
        /// Mazo inicial: las 45 cartas base (cada tipo de daño con costo 1 a 5) + las 5 de utilidad,
        /// y después 5 sabotajes y las respuestas. Se baraja con la semilla de la partida, así que
        /// los dos jugadores tienen el mismo mazo y en el mismo orden: los diferencia cómo lo usan
        /// y qué aumentos eligen.
        /// </summary>
        void ArmarMazo(Enfrentamiento e)
        {
            e.mazo.Clear();
            foreach (var c in mazoInicializador.Catalogo)
            {
                if (c == null) continue;
                // en Solo no hay sabotajes: Antimagia no sirve
                if (ModoPartida.Solo && c.utilidad == TipoUtilidad.Antimagia) continue;
                e.mazo.Add(c);
            }
            e.Barajar(e.mazo);
            ArmarMazoSabotaje(e);
        }

        // ---------------------------------------------------------------- pisos

        IEnumerator EmpezarPiso(int numero)
        {
            ocupado = true;
            piso = numero;
            var enemigo = secuencia.Enemigo(piso);
            foreach (var e in peleas)
            {
                e.enemigo = enemigo;
                e.vidaEnemigo = enemigo.vida;
                e.estados.Clear();
                e.cadena.Reiniciar();
                e.rachaTipo = null; e.rachaCuenta = 0;
                e.imbuirTurnos = 0; e.imbuyoEnTurno = -1;
                e.mana.NuevoEnemigo();
                e.turno = 0;
                e.turnoPreparado = false;
                e.bloqueosSeguidos = e.enfriamientoBloqueo = 0;
                e.muerto = e.sinTurnos = false;
                // Solo: J2 no juega (su lado queda terminado desde el principio)
                if (ModoPartida.Solo && e.jugador == 2) e.sinTurnos = true;
                e.seLevanto = e.penitenciaLanzada = false;
                e.puntosPiso = 0;
                e.descarte.AddRange(e.retenidas);
                e.retenidas.Clear();
                // las quemadas vuelven al mazo en el piso nuevo; la Penitencia se va con el Caballero
                e.descarte.AddRange(e.agotadas);
                e.agotadas.Clear();
                foreach (Transform t in Guardadas(e)) if (t.TryGetComponent<CardView>(out var vg)) vg.LimpiarEstados();
            }

            // empieza J1 en cada piso
            // en línea cada teléfono juega solo su pelea
            int primero = EnLinea ? Yo : 1;
            if (partida.JugadorActivo != primero) partida.SiguienteTurno();
            MostrarEnemigoDe(Actual);
            if (piso > 0 && panelEnemigo != null) yield return panelEnemigo.Entrar();
            string nombrePiso = secuencia.pisos[piso].nombre;
            yield return Aviso($"Piso {piso + 1}/{secuencia.Pisos} · {nombrePiso}", enemigo.nombre.ToUpperInvariant(),
                enemigo.EsJefe ? PaletaUI.Rojo : PaletaUI.Oro, null);
            yield return EmpezarTurno(Actual);
        }

        IEnumerator TerminarPiso()
        {
            ocupado = true;
            manoCartas.Activa = false;
            string a = ModoPartida.Solo || EnLinea ? $"{Actual.puntosPiso} puntos"
                : $"{Ajustes.NombreCorto(1)} {peleas[0].puntosPiso}  ·  {Ajustes.NombreCorto(2)} {peleas[1].puntosPiso}";
            yield return Aviso($"Piso {piso + 1} terminado", a, PaletaUI.Oro, null, 16);
            // la ronda (piso) del GestorPartida avanza cuando los dos terminaron su bicho
            partida.AvanzarRonda();
            if (partida.PartidaTerminada && EnLinea) { yield return GanarPorLlegada(); yield break; }
            if (partida.PartidaTerminada)
            {
                yield return Aviso("Fin de la partida", "¡A CONTAR!", PaletaUI.Oro, null);
                if (controladorFinPartida != null) controladorFinPartida.FinalizarPartida();
                yield break;
            }
            yield return OfrecerAumento(piso);
            yield return EmpezarPiso(piso + 1);
        }

        // ---------------------------------------------------------------- turnos

        /// <summary>Empieza el turno de e: sube el turno y el maná, roba la mano y revisa sabotajes.</summary>
        /// <summary>
        /// La parte del turno que se ve quieta: maná nuevo, intención del bicho y la mano guardada.
        /// Se hace con "Pasa el dispositivo" tapando la pantalla, para que al destaparla ya esté todo
        /// listo (antes se veía un instante el maná del turno anterior, en 0, y las cartas grises).
        /// </summary>
        void PrepararTurno(Enfrentamiento e)
        {
            if (e.turnoPreparado) return;
            e.turnoPreparado = true;
            e.turno++;
            e.mana.EmpezarTurno(e.turno);
            e.jugoEsteTurno = e.bonoCadenaDado = false;
            e.colocoEsteTurno = e.usoReservaEsteTurno = e.cebosDisparados = false;
            e.absorbeTemporal.Clear();
            e.ocultoPorNiebla = false;
            e.cadena.Reiniciar();
            e.rachaCuenta = 0;
            DecidirIntencion(e);
            if (panelEnemigo != null) panelEnemigo.OcultarResistencias(false);
            manoCartas.DescartarMano();
            marcadas.Clear();
            RecuperarMano(e);
        }

        IEnumerator EmpezarTurno(Enfrentamiento e)
        {
            ocupado = true;
            Sonar("turno", 0.02f);
            PrepararTurno(e);
            e.turnoPreparado = false;
            RobarMano(e);
            AumentosAlEmpezarTurno(e);
            PrismaticosAlEmpezarTurno(e);
            Refrescar();
            yield return new WaitForSeconds(0.3f);
            yield return RevisarSabotajes(e, CondicionSabotaje.EmpiezaTurno, null);
            ocupado = false;
            Refrescar();
        }

        /// <summary>
        /// Roba (la mano guardada ya volvió en PrepararTurno): al menos 2 (3 con Mano grande, más si le metieron una
        /// Avalancha) o hasta tener 5. Si se desborda, se queman las más viejas.
        /// </summary>
        void RobarMano(Enfrentamiento e)
        {
            var penitencia = e.enemigo != null ? e.enemigo.estadoCartas : null;
            if (penitencia != null)
                foreach (var v in manoCartas.CartasEnMano()) foreach (var x in v.Estados) if (x == penitencia) marcadas.Add(v);
            int tengo = manoCartas.CartasEnMano().Count;
            int robo = Mathf.Max(RoboPorTurno + (TamanoManoDe(e) - tamanoMano) + e.robarExtra, ManoInicial - tengo);
            e.robarExtra = 0;
            Robar(e, robo);
        }

        public void SaltarTurno()
        {
            if (Seleccionando) CancelarSeleccion();
            if (ocupado || partida == null || partida.PartidaTerminada) return;
            
            StartCoroutine(Pasar());
        }

        IEnumerator Pasar()
        {
            ocupado = true;
            manoCartas.Cancelar();
            var e = Actual;
            // lo que no se jugó se guarda para el próximo turno (mano persistente)
            GuardarMano(e);
            marcadas.Clear();
            e.capacidadMenos = 0;
            Refrescar();

            if (!e.jugoEsteTurno) { SumarTodoONada(e); yield return RevisarSabotajes(e, CondicionSabotaje.PasaSinJugar, null); }
            e.mana.TerminarTurno();
            e.cadena.Reiniciar();
            if (e.imbuirTurnos > 0) e.imbuirTurnos--;

            // actúa su bicho
            if (!e.Terminado) yield return TurnoEnemigo(e);
            if (!e.Terminado && e.turno >= e.enemigo.limiteTurnos)
            {
                e.sinTurnos = true;
                yield return Aviso($"{Ajustes.NombreCorto(e.jugador)} se quedó sin turnos", "¡TIEMPO!", PaletaUI.Rosa, null);
            }
            yield return SiguienteTurno();
        }

        /// <summary>Decide a quién le toca: al otro si sigue peleando; si no, al mismo; si ninguno, fin del piso.</summary>
        IEnumerator SiguienteTurno()
        {
            var e = Actual;
            var otro = Rival;
            if (EnLinea)
            {
                // simultáneo: el rival juega en su teléfono; aquí se sigue con el propio piso
                if (e.Terminado) yield return TerminarPiso();
                else yield return EmpezarTurno(e);
                yield break;
            }
            if (e.Terminado && otro.Terminado) { yield return TerminarPiso(); yield break; }

            if (!otro.Terminado)
            {
                string texto = e.Terminado ? $"{Ajustes.NombreCorto(e.jugador)} terminó su piso · turno de" : "El enemigo actuó · turno de";
                if (pasaDispositivo != null)
                    yield return pasaDispositivo.Mostrar(texto, otro.jugador, partida.ObtenerPuntosTotales(1),
                        partida.ObtenerPuntosTotales(2), $"PISO {piso + 1}/{secuencia.Pisos}", () =>
                        {
                            // con la pantalla tapada: así no se ve la mano del otro
                            partida.SiguienteTurno();
                            MostrarEnemigoDe(Actual);
                            PrepararTurno(Actual);
                            Refrescar();
                        });
                else partida.SiguienteTurno();
                MostrarEnemigoDe(Actual);
                yield return EmpezarTurno(Actual);
            }
            else
            {
                // el rival ya terminó: sigue el mismo jugador (en Solo, sin aviso)
                if (!ModoPartida.Solo) yield return Aviso($"{Ajustes.NombreCorto(otro.jugador)} ya terminó", $"TURNO {e.turno + 1}", PaletaUI.DeJugador(e.jugador), null);
                yield return EmpezarTurno(e);
            }
        }

        // ---------------------------------------------------------------- mano y zona

        int CostoDe(CardView v) => v != null ? v.Costo : 0;

        int CostoZona()
        {
            int total = 0;
            foreach (var c in manoCartas.CartasEnZona()) total += CostoDe(c);
            return total;
        }

        void AlElegirCarta(CardView vista)
        {
            if (Seleccionando && !ocupado && vista != null) { TocarEnSeleccion(vista); return; }
            if (ocupado || vista == null || vista.Carta == null || manoCartas.EnZona(vista)) return;
            var e = Actual;
            var carta = vista.Carta;
            if (carta.categoria == CategoriaCarta.Sabotaje) { StartCoroutine(ColocarSabotaje(vista)); return; }
            if (carta.categoria == CategoriaCarta.Respuesta)
            {
                if (carta.respuesta == TipoRespuesta.Prevision) { StartCoroutine(JugarPrevision(vista)); return; }
                MostrarAviso("Se juega como respuesta a un sabotaje");
                return;
            }
            // el maná se revisa ANTES de mover la carta (antes iba al centro y rebotaba)
            if (CostoDe(vista) > e.mana.Disponible - CostoZona())
            {
                MostrarAviso("¡No te alcanza el maná!");
                return;
            }
            var noEntra = NoEntraEnZona(vista, e);
            if (noEntra != null) { MostrarAviso(noEntra); return; }
            if (carta.categoria == CategoriaCarta.Utilidad) { StartCoroutine(JugarUtilidad(vista)); return; }
            if (EsArma(vista)) { StartCoroutine(CargarArma(vista)); return; }
            if (carta.velocidad == Velocidad.Rafaga && !Generada(vista)) { StartCoroutine(JugarRafaga(vista)); return; }
            manoCartas.MoverAZona(vista);
            Refrescar();
        }

        void AlDevolverCarta(CardView vista)
        {
            if (ocupado || vista == null || !manoCartas.EnZona(vista)) return;
            manoCartas.MoverAMano(vista);
            Refrescar();
        }

        // ---------------------------------------------------------------- jugar

        static string IdTipo(TipoDano t) => TiposDanoUtil.Id(t);

        CartaDano ADano(CardView v, bool critico) => ADano(v.Carta, v, critico);

        CartaDano ADano(CartaSO c, CardView v, bool critico)
        {
            var d = new CartaDano { nombre = c.nombreCarta, valorBase = c.valorBase, critico = critico, origen = v, rafaga = c.velocidad == Velocidad.Rafaga };
            if (c.EsFisica) d.fisico = IdTipo(c.tipoDano);
            else if (c.compuestos == null || c.compuestos.Length == 0) d.elementos.Add(IdTipo(c.tipoDano));
            if (c.elementosExtra != null)
                foreach (var x in c.elementosExtra)
                {
                    var id = IdTipo(x);
                    if (TiposDanoUtil.EsFisico(x)) { if (string.IsNullOrEmpty(d.fisico)) d.fisico = id; }
                    else if (!d.elementos.Contains(id)) d.elementos.Add(id);
                }
            // compuestos directos (Fase 10b): un aumento puede hacer Explosivo sin combinar
            if (c.compuestos != null)
                foreach (var k in c.compuestos)
                    if (catalogo.EsCompuesto(k) && !d.elementos.Contains(k)) d.elementos.Insert(0, k);
            return d;
        }

        List<CartaDano> ZonaADano(List<CardView> zona, Enfrentamiento e, bool tirarCriticos)
        {
            var l = new List<CartaDano>();
            foreach (var v in zona)
                if (v != null && v.Carta != null && v.Carta.EsAtaque && !Generada(v))
                    AgregarDisparos(l, v, tirarCriticos && TiraCritico(e));
            AgregarEspeciales(l, zona, e);
            if (tirarCriticos && l.Count > 0 && l.Exists(d => d.origen is CardView cv && Generada(cv)) && TiraCritico(e))
                foreach (var d in l) if (d.origen is CardView cv && Generada(cv)) d.critico = true;
            return l;
        }

        public void AlJugar()
        {
            if (Seleccionando) { CancelarSeleccion(); return; }
            if (ocupado || partida == null || partida.PartidaTerminada) return;
            var zona = manoCartas.CartasEnZona();
            if (zona.Count == 0) { MostrarAviso("¡Pon al menos una carta en la zona!"); return; }
            if (CostoZona() > Actual.mana.Disponible) { MostrarAviso("¡No te alcanza el maná!"); return; }
            var noJuega = NoSePuedeJugar(Actual);
            if (noJuega != null) { MostrarAviso(noJuega); return; }
            
            int quemar = QuemarParaJugar(zona);
            if (quemar > 0)
            {
                EmpezarSeleccion(quemar, "Para jugarla quema", zona, l =>
                {
                    QuemarCartas(Actual, l);
                    StartCoroutine(Jugar(zona));
                });
                return;
            }
            StartCoroutine(Jugar(zona));
        }

        IEnumerator Jugar(List<CardView> zona)
        {
            ocupado = true;
            manoCartas.Cancelar();
            manoCartas.Activa = false;
            var e = Actual;
            int costo = CostoZona();
            int deReserva = e.mana.Pagar(costo);
            e.jugoEsteTurno = true;
            if (deReserva > 0) { e.usoReservaEsteTurno = true; yield return RevisarSabotajes(e, CondicionSabotaje.GastaReserva, null); }

            bool todaLaMano = manoCartas.CartasEnMano().Count == 0;
            var cartas = ZonaADano(zona, e, true);
            yield return DispararCargas(e, zona, cartas);
            yield return AntesDeGolpes(e, zona);
            yield return Resolver(e, cartas, zona);
            if (todaLaMano) SumarTodoONada(e);
            yield return DespuesDeJugar(e, zona);

            // las jugadas van al descarte (las de Penitencia dejan de estar marcadas)
            foreach (var v in zona)
            {
                if (v == null) continue;
                marcadas.Remove(v);
                // los hechizos prohibidos se gastan; el resto vuelve al ciclo del mazo
                if (v.Carta != null && v.Carta.especial != "prohibido" && !Generada(v)) e.descarte.Add(v.Carta);
            }
            manoCartas.DescartarZona();
            yield return DespuesDeGolpes(e);
            ocupado = false;
            Refrescar();
        }

        IEnumerator JugarRafaga(CardView vista)
        {
            ocupado = true;
            manoCartas.Activa = false;
            var e = Actual;
            int deReserva = e.mana.Pagar(CostoDe(vista));
            e.jugoEsteTurno = true;
            if (deReserva > 0) { e.usoReservaEsteTurno = true; yield return RevisarSabotajes(e, CondicionSabotaje.GastaReserva, null); }
            var lista = new List<CardView> { vista };
            var rafaga = new List<CartaDano>();
            AgregarDisparos(rafaga, vista, TiraCritico(e));
            yield return DispararCargas(e, lista, rafaga);
            yield return Resolver(e, rafaga, lista);
            marcadas.Remove(vista);
            e.descarte.Add(vista.Carta);
            manoCartas.Descartar(vista);
            yield return DespuesDeGolpes(e);
            ocupado = false;
            Refrescar();
        }

        /// <summary>Calcula con el motor y anima cada golpe; suma puntos y aplica efectos.</summary>
        IEnumerator Resolver(Enfrentamiento e, List<CartaDano> cartas, List<CardView> vistas)
        {
            if (cartas.Count == 0) yield break;
            // Cebo elemental y Escudo prestado se revisan antes (cambian el bicho de esta jugada)
            foreach (var v in vistas) yield return RevisarSabotajes(e, CondicionSabotaje.JuegaCarta, v.Carta);

            // crítico por golpe (C8), con el flujo de azar del jugador; hoy nadie da probabilidad
            var bicho = e.Bicho();
            int eslabonesAntes = e.cadena.eslabones;
            var res = MotorDano.Calcular(cartas, bicho, JugadorDe(e), e.cadena, parametros, catalogo);
            e.ultimoTexto = res.Texto;
            foreach (var g in res.golpes)
                if (g.imbuyeFisico != null)
                {
                    e.imbuirFisico = g.imbuyeFisico; e.imbuirElemento = g.imbuyeElemento;
                    e.imbuirTurnos = 2; e.imbuyoEnTurno = e.turno;
                    if (panelEnemigo != null)
                        panelEnemigo.Texto($"¡{catalogo.Nombre(g.imbuyeFisico)} imbuido de {catalogo.Nombre(g.imbuyeElemento)}!".ToUpperInvariant(),
                            tiposDano != null ? tiposDano.ColorDe(g.imbuyeElemento) : PaletaUI.Oro);
                }
            Debug.Log($"[Combate] J{e.jugador} vs {e.enemigo.nombre}\n{res.Texto}");

            // Rompecadenas: al llegar a 3 eslabones la cadena vuelve a ×1
            if (eslabonesAntes < 3 && e.cadena.eslabones >= 3) yield return RevisarSabotajes(e, CondicionSabotaje.TresEslabones, null);

            int i = 0;
            foreach (var g in res.golpes)
            {
                yield return AnimarGolpe(e, g, i++, res.golpes.Count);
                if (e.vidaEnemigo <= 0 && !(e.enemigo.levantarse && !e.seLevanto)) break;
                if (e.vidaEnemigo <= 0) yield return Levantarse(e);
            }
            // las defensas que quitó el motor (Magnético, Radiante, Escudo/Barrera gastados) salen de los estados
            SincronizarDefensas(e, bicho);
            if (e.vidaEnemigo > 0) yield return AplicarEfectos(e, res);
            if (!e.bonoCadenaDado && e.cadena.eslabones >= 4)
            {
                e.bonoCadenaDado = true;
                SumarPuntos(e, BonoCadenaLarga, null);
                if (panelEnemigo != null) panelEnemigo.Texto($"¡CADENA x{e.cadena.C:0.0}!", PaletaUI.Oro);
            }
        }

        IEnumerator AnimarGolpe(Enfrentamiento e, Golpe g, int indice, int total)
        {
            int antes = e.vidaEnemigo;
            var color = tiposDano != null ? tiposDano.ColorDe(g.principal ?? g.fisico) : PaletaUI.Rojo;
            Vector2 donde = total <= 1 ? new Vector2(0, -0.2f) : new Vector2(indice % 2 == 0 ? -0.6f : 0.6f, 0.4f - 0.3f * (indice % 3));
            if (g.cura)
            {
                int cura = -g.valor;
                e.vidaEnemigo = Mathf.Min(e.enemigo.vida, e.vidaEnemigo + cura);
                if (panelEnemigo != null)
                {
                    panelEnemigo.Texto("¡ABSORBE!", PaletaUI.Rosa);
                    yield return panelEnemigo.Curar(cura, antes, e.vidaEnemigo, e.enemigo.vida);
                }
                yield break;
            }
            if (g.bloqueado)
            {
                if (panelEnemigo != null) panelEnemigo.RecibirGolpe(0, Color.white, true);
                yield return new WaitForSeconds(0.5f);
                yield break;
            }
            if (g.inmune)
            {
                if (panelEnemigo != null) panelEnemigo.Texto("INMUNE", PaletaUI.Suave);
                yield return new WaitForSeconds(0.45f);
                yield break;
            }
            int dano = g.valor;
            e.vidaEnemigo = Mathf.Max(0, e.vidaEnemigo - dano);
            // puntos: daño útil + 25 % del sobrante, y estilo (reacción, fusión, debilidad)
            int util = Mathf.Min(dano, antes);
            int pts = util + Mathf.RoundToInt((dano - util) * Overkill);
            if (g.reacciona || (g.fusion && g.compuesto != null)) pts += BonoReaccion;
            if (g.factores.R > 1.001) pts += BonoDebilidad;
            SumarPuntos(e, pts, g.principal ?? g.fisico);
            if (panelEnemigo != null)
            {
                panelEnemigo.Impacto(dano, color, donde, EfectoDe(g));
                if (g.compuesto != null) panelEnemigo.Texto(catalogo.Nombre(g.compuesto).ToUpperInvariant(), color);
                panelEnemigo.MostrarVida(e.vidaEnemigo, e.enemigo.vida);
            }
            Refrescar();
            yield return new WaitForSeconds(total > 1 ? 0.45f : 0.7f);
        }

        static EnemyPanel.Efecto EfectoDe(Golpe g)
        {
            switch (g.principal)
            {
                case CatalogoElementos.Fuego: return EnemyPanel.Efecto.Fuego;
                case CatalogoElementos.Hielo: return EnemyPanel.Efecto.Hielo;
                case CatalogoElementos.Rayo: return EnemyPanel.Efecto.Rayo;
                case null: break;
                default: return g.compuesto != null ? EnemyPanel.Efecto.Explosion : EnemyPanel.Efecto.Rayo;
            }
            switch (g.fisico)
            {
                case CatalogoElementos.Perforante: return EnemyPanel.Efecto.Bala;
                case CatalogoElementos.Impacto: return EnemyPanel.Efecto.ExplosionGrande;
                default: return EnemyPanel.Efecto.Explosion;
            }
        }

        /// <summary>Cada punto de ataque del bicho quita esto de puntos al jugador.</summary>
        const int PuntosPorGolpe = 5;

        /// <summary>Quita puntos del piso actual (nunca baja de 0). Devuelve cuántos quitó.</summary>
        int RestarPuntos(Enfrentamiento e, int pts)
        {
            int quitados = Mathf.Min(pts, e.puntosPiso);
            if (quitados <= 0) return 0;
            e.puntosPiso -= quitados;
            partida.RestarPuntos(e.jugador, quitados);
            puntuacionActualizada?.Invoke(partida.ObtenerPuntosTotales(e.jugador));
            return quitados;
        }

        void SumarPuntos(Enfrentamiento e, int pts, string tipo)
        {
            if (pts <= 0) return;
            e.puntosPiso += pts;
            partida.SumarPuntos(e.jugador, pts);
            if (!string.IsNullOrEmpty(tipo)) Estadisticas.SumarDano(e.jugador, tipo, pts);
            puntuacionActualizada?.Invoke(partida.ObtenerPuntosTotales(e.jugador));
        }

        /// <summary>Muerte, Penitencia y Caballero después de una jugada.</summary>
        IEnumerator DespuesDeGolpes(Enfrentamiento e)
        {
            if (e.vidaEnemigo > 0) yield return RevisarPenitencia(e);
            if (e.vidaEnemigo <= 0 && !e.muerto) yield return Matar(e);
        }

        IEnumerator Matar(Enfrentamiento e)
        {
            e.muerto = true;
            int nivel = Mathf.Clamp((int)e.enemigo.nivel, 0, BonoMatar.Length - 1);
            int sobrantes = Mathf.Max(0, e.enemigo.limiteTurnos - e.turno);
            SumarPuntos(e, BonoMatar[nivel] + sobrantes * BonoPorTurnoSobrante, null);
            PremioArma(e);
            if (panelEnemigo != null) yield return panelEnemigo.Morir();
            yield return Aviso($"+{BonoMatar[nivel]} por matarlo · +{sobrantes * BonoPorTurnoSobrante} por {sobrantes} turnos sobrantes",
                "¡DERROTADO!", PaletaUI.Menta, null, 24);
            // ya no juega más en este piso: pasa directo
            GuardarMano(e);
            e.mana.TerminarTurno();
            yield return SiguienteTurno();
        }

        // ---------------------------------------------------------------- pantalla

        void MostrarEnemigoDe(Enfrentamiento e)
        {
            if (panelEnemigo == null || e.enemigo == null) return;
            panelEnemigo.Mostrar(e.enemigo, tiposDano);
            panelEnemigo.MostrarVida(e.vidaEnemigo, e.enemigo.vida);
            panelEnemigo.MostrarEstados(e.estados);
            panelEnemigo.MostrarEscudo(e.Tiene("escudo"));
            panelEnemigo.OcultarResistencias(e.ocultoPorNiebla);
            var (intencion, colorIntencion) = TextoIntencion(e);
            panelEnemigo.MostrarIntencion(intencion, colorIntencion);
            if (e.muerto) panelEnemigo.Apagar(); else panelEnemigo.Reaparecer();
        }

        void Refrescar()
        {
            if (partida == null || peleas[0] == null) return;
            var e = Actual;
            for (int j = 1; j <= 2; j++)
            {
                var p = peleas[j - 1];
                var hud = j == 1 ? hudJugador1 : hudJugador2;
                if (hud == null) continue;
                hud.gameObject.SetActive(!(ModoPartida.Solo && j == 2));
                if (!hud.gameObject.activeSelf) continue;
                // en línea, del rival solo se sabe lo que manda: su piso, sus puntos y su bicho
                if (EnLinea && j != Yo) { hud.Mostrar(j, 0, 0, rivalTotal, false, TextoRival()); continue; }
                string bicho = p.muerto ? "bicho muerto" : $"bicho {Mathf.Max(0, p.vidaEnemigo)}/{p.enemigo?.vida}";
                int enMano = p == e ? manoCartas.CartasEnMano().Count + manoCartas.CartasEnZona().Count : Guardadas(p).childCount;
                string boca = $" · mano {enMano}/{CapacidadDe(p)}" + (p.sabotajes.Count > 0 ? $" · {p.sabotajes.Count} boca abajo" : "") + EstadoPrismaticos(p);
                hud.Mostrar(j, 0, 0, partida.ObtenerPuntosTotales(j), j == Activo, bicho + boca);
                hud.MostrarAumentos(p.aumentos);
            }
            if (panelEnemigo != null) { var (ti, ci) = TextoIntencion(e); panelEnemigo.MostrarIntencion(ti, ci); }
            MostrarEfectosEnemigo(e);
            int costo = CostoZona();
            if (barraMana != null) barraMana.Mostrar(e.mana.Mana, e.mana.Maximo, e.mana.Reserva, costo);
            if (textoRonda != null) textoRonda.text = $"PISO {piso + 1}/{secuencia.Pisos}";
            if (textoTurno != null) textoTurno.text = $"TURNO {e.turno}/{e.enemigo?.limiteTurnos} · {Ajustes.NombreCorto(e.jugador)}";
            if (textoMazo != null) textoMazo.text = e.mazo.Count.ToString();
            if (casillasPiso != null)
                for (int i = 0; i < casillasPiso.Length; i++)
                {
                    if (casillasPiso[i] == null) continue;
                    casillasPiso[i].gameObject.SetActive(i < secuencia.Pisos);
                    casillasPiso[i].color = i < piso ? PaletaUI.Menta : i == piso ? (i == secuencia.Pisos - 1 && secuencia.Pisos > 1 ? PaletaUI.Rojo : PaletaUI.Oro) : PaletaUI.Hueco;
                }

            int disponible = e.mana.Disponible - costo;
            foreach (var c in manoCartas.CartasEnMano()) c.SetJugable(EsJugable(c, disponible, e));
            foreach (var c in manoCartas.CartasEnZona()) c.SetJugable(true);
            bool zonaVacia = manoCartas.CartasEnZona().Count == 0;
            if (textoPista != null) textoPista.gameObject.SetActive(zonaVacia);
            MostrarVistaPrevia(e);
            if (botonJugar != null) botonJugar.interactable = !ocupado && !zonaVacia;
            if (botonSaltarTurno != null) botonSaltarTurno.interactable = !ocupado;
            manoCartas.Activa = !ocupado && !partida.PartidaTerminada;
            EnviarEstado();
            uiRefrescada?.Invoke();
        }

        bool EsJugable(CardView c, int disponible, Enfrentamiento e)
        {
            if (c.Carta == null) return false;
            if (c.Carta.categoria == CategoriaCarta.Sabotaje) return PuedeColocar(e, c) == null;
            if (c.Carta.categoria == CategoriaCarta.Respuesta) return c.Carta.respuesta == TipoRespuesta.Prevision && CostoDe(c) <= disponible;
            if (c.Datos.Es(DatosCarta.Arsenal) && e.arsenal.Count == 0) return false;
            if (c.Carta.categoria == CategoriaCarta.Utilidad) return CostoDe(c) <= disponible;
            return CostoDe(c) <= disponible;
        }

        /// <summary>Vista previa (§5.4): lo que haría la zona; "¡ABSORBE!" en Rosa si algo cura.</summary>
        void MostrarVistaPrevia(Enfrentamiento e)
        {
            if (textoAviso == null || avisoEnCurso != null) return;
            if (Seleccionando) { AvisoSeleccion(); return; }
            var zona = manoCartas.CartasEnZona();
            var cartas = ZonaADano(zona, e, false);
            if (cartas.Count == 0 || e.enemigo == null) { textoAviso.gameObject.SetActive(false); return; }
            var r = MotorDano.Calcular(cartas, e.Bicho(), JugadorDe(e), e.cadena.Clonar(), parametros, catalogo);
            var partes = new List<string>();
            bool absorbe = false;
            foreach (var g in r.golpes)
            {
                if (g.cura) { absorbe = true; partes.Add("cura " + (-g.valor)); }
                else partes.Add((g.compuesto != null ? catalogo.Nombre(g.compuesto) + " " : "") + (g.inmune ? "INMUNE" : g.bloqueado ? "bloq." : g.valor.ToString()));
            }
            textoAviso.gameObject.SetActive(true);
            var poker = VistaPoker(zona);
            textoAviso.text = (poker != null ? poker + ": " : "") + (absorbe ? "¡ABSORBE! " : "") + string.Join(" → ", partes) + $" = {r.Total}";
            textoAviso.color = absorbe ? PaletaUI.Rosa : PaletaUI.Oro;
        }

        string Describir(CardView v)
        {
            var c = v.Carta;
            if (c == null) return "";
            if (Generada(v)) return DescribirGenerada(v, Actual);
            if (c.categoria == CategoriaCarta.Utilidad)
                return $"UTILIDAD · cuesta {CostoDe(v)}\n{c.descripcion}";
            if (!c.EsAtaque)
                return $"{(c.categoria == CategoriaCarta.Sabotaje ? "SABOTAJE" : "RESPUESTA")} · {NombreVelocidad(c.velocidad)}\n{c.descripcion}" +
                       (c.categoria == CategoriaCarta.Sabotaje ? $"\nSe paga con {CostoDe(v)} de reserva." : "");
            var e = Actual;
            var tipos = new List<string> { tiposDano?.Buscar(IdTipo(c.tipoDano))?.nombre ?? c.tipoDano.ToString() };
            if (c.elementosExtra != null) foreach (var x in c.elementosExtra) tipos.Add(tiposDano?.Buscar(IdTipo(x))?.nombre ?? x.ToString());
            string texto = $"Cuesta {CostoDe(v)} · {NombreVelocidad(c.velocidad)}\n{c.valorBase} de daño {string.Join(" + ", tipos).ToLowerInvariant()}.";
            if (e?.enemigo != null && !e.ocultoPorNiebla)
            {
                var r = MotorDano.Calcular(ZonaADano(new List<CardView> { v }, e, false), e.Bicho(), JugadorDe(e), e.cadena.Clonar(), parametros, catalogo);
                var g = r.golpes[0];
                string que = g.cura ? $"¡lo cura {-g.valor}!" : g.inmune ? "INMUNE" : g.bloqueado ? "bloqueado" : $"{g.valor}";
                if (g.compuesto != null && !g.cura) que += $" ({catalogo.Nombre(g.compuesto)})";
                texto += $"\nContra {e.enemigo.nombre}: {que}";
            }
            if (!string.IsNullOrEmpty(c.descripcion)) texto += "\n" + c.descripcion;
            if (c.quemarAlJugar > 0) texto += $"\nPara jugarla quemas {c.quemarAlJugar} cartas de tu mano (las eliges).";
            return texto;
        }

        static string NombreVelocidad(Velocidad v) => v == Velocidad.Rafaga ? "Ráfaga" : v == Velocidad.Rapida ? "Rápida" : "Lenta";

        void MostrarAviso(string mensaje)
        {
            if (textoAviso == null) { Debug.Log(mensaje); return; }
            if (avisoEnCurso != null) StopCoroutine(avisoEnCurso);
            avisoEnCurso = StartCoroutine(AvisoTemporal(mensaje));
        }

        IEnumerator AvisoTemporal(string mensaje)
        {
            textoAviso.text = mensaje;
            textoAviso.color = PaletaUI.Rosa;
            textoAviso.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(duracionAviso * 0.6f);
            avisoEnCurso = null;
            Refrescar();
        }

        /// <summary>Press Start 2P dibuja la Á, É, Í, Ó y Ú mayúsculas como minúsculas: se quitan.</summary>
        static string SinTildes(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var d = s.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(d.Length);
            foreach (var ch in d)
                if (ch == '̃' || System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            return sb.ToString().Normalize(System.Text.NormalizationForm.FormC);
        }

        /// <summary>Tapa la pantalla con un aviso grande; con la pantalla tapada corre "mientras".</summary>
        IEnumerator Aviso(string texto, string grande, Color color, Action mientras, int tamano = 24)
        {
            if (avisoGrande == null) { mientras?.Invoke(); yield break; }
            avisoGrande.blocksRaycasts = true;
            avisoTexto.text = texto;
            avisoJugador.text = SinTildes(grande);
            avisoJugador.fontSize = tamano;
            avisoJugador.color = color;
            yield return new WaitForSeconds(0.3f);
            for (float t = 0; t < 0.15f; t += Time.deltaTime) { avisoGrande.alpha = t / 0.15f; yield return null; }
            avisoGrande.alpha = 1;
            mientras?.Invoke();
            yield return new WaitForSeconds(1.1f);
            for (float t = 0; t < 0.2f; t += Time.deltaTime) { avisoGrande.alpha = 1f - t / 0.2f; yield return null; }
            avisoGrande.alpha = 0;
            avisoGrande.blocksRaycasts = false;
        }
    }
}
