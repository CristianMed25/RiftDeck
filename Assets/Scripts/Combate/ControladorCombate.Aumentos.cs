using System.Collections;
using System.Collections.Generic;
using RiftDeck.Combate.Motor;
using RiftDeck.UI;
using UnityEngine;

namespace RiftDeck.Combate
{
    /// <summary>
    /// Aumentos estilo TFT conectados al combate nuevo (Fases 9 y 10b). En Escala hay una oferta
    /// entre piso y piso (plata y oro en orden al azar y la última prismática); en Partida rápida,
    /// una al empezar. Los dos ven las mismas 3 opciones (flujo "aumentos") y cada uno elige la suya.
    /// Plata y Oro son modificadores del motor; RAAWR y Hechizos prohibidos meten cartas con tipos
    /// reales (las armas de bala son Perforante y la Bazuca y el Misil hacen Explosivo directo).
    /// </summary>
    public partial class ControladorCombate
    {
        [Header("Aumentos (Fase 9 y 10b)")]
        [Tooltip("Solo los que ya funcionan en el combate nuevo")]
        [SerializeField] DatosAumento[] catalogoAumentos;
        [SerializeField] PantallaAumentos pantallaAumentos;
        [Tooltip("Las 6 armas de RAAWRMERICA, en el orden de CartasEspeciales.Armas")]
        [SerializeField] CartaSO[] cartasArma;
        [Tooltip("Los 6 hechizos prohibidos, en el orden de CartasEspeciales.Hechizos")]
        [SerializeField] CartaSO[] cartasProhibidas;

        const float ProbCritico = 0.25f;
        // Valores ajustados el 9 dic (provisionales)
        const double FiloPct = 15, EspecialistaPct = 30, TodoONadaPct = 20;
        const int TodoONadaMax = 5;
        const float ProhibidoBase = 0.125f, ProhibidoPaso = 0.025f, ProhibidoTope = 0.25f;

        List<CalidadAumento> calidades;

        int OfertasTotales => ModoPartida.Rapida ? 1 : Mathf.Max(0, secuencia.Pisos - 1);

        /// <summary>Modificadores del jugador para el motor (Filo, Especialista, Todo o nada).</summary>
        JugadorDano JugadorDe(Enfrentamiento e)
        {
            var j = new JugadorDano();
            if (e.Aumento("filo")) j.campos += FiloPct;
            if (e.Aumento("todo")) j.campos += TodoONadaPct * e.todoONada;
            if (e.Aumento("especialista")) j.contraDebil = EspecialistaPct;
            SumarArcanos(e, j);
            if (e.imbuirTurnos > 0 && !string.IsNullOrEmpty(e.imbuirElemento)) { j.imbuir = e.imbuirElemento; j.imbuirFisico = e.imbuirFisico; }
            j.puedeImbuir = e.imbuyoEnTurno != e.turno;
            return j;
        }

        int TamanoManoDe(Enfrentamiento e) => tamanoMano + (e.Aumento("mano") ? 1 : 0);

        /// <summary>Calidad de la oferta n (0..total−1): plata y oro al azar, la última prismática.</summary>
        CalidadAumento CalidadDe(int n, int total)
        {
            // cualquier oferta puede ser prismática (20 %); la última lo es siempre
            if (calidades == null)
            {
                var rng = new System.Random(ModoPartida.Flujo("calidades"));
                calidades = new List<CalidadAumento>();
                for (int i = 0; i < total - 1; i++)
                {
                    double r = rng.NextDouble();
                    calidades.Add(r < ProbPrismatica ? CalidadAumento.Prismatico : r < ProbPrismatica + (1 - ProbPrismatica) / 2 ? CalidadAumento.Plata : CalidadAumento.Oro);
                }
                calidades.Add(CalidadAumento.Prismatico);
            }
            return calidades[Mathf.Clamp(n, 0, calidades.Count - 1)];
        }

        /// <summary>Las 3 opciones de la oferta n: de su calidad; si no alcanzan, se completan con oro.</summary>
        const double ProbPrismatica = 0.2;

        /// <summary>Los aumentos que ya salieron en una oferta no se repiten (con 4 prismáticos, la 2.ª oferta prismática se completa con Oro).</summary>
        readonly HashSet<DatosAumento> yaOfrecidos = new HashSet<DatosAumento>();

        List<DatosAumento> Opciones(int n, CalidadAumento calidad)
        {
            var rng = new System.Random(ModoPartida.Flujo("aumentos") + n * 7919);
            var de = new List<DatosAumento>();
            var resto = new List<DatosAumento>();
            foreach (var a in catalogoAumentos)
                if (a != null && !yaOfrecidos.Contains(a)) (a.calidad == calidad ? de : resto).Add(a);
            void Barajar(List<DatosAumento> l) { for (int i = l.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (l[i], l[k]) = (l[k], l[i]); } }
            Barajar(de); Barajar(resto);
            resto.Sort((x, y) => (y.calidad == CalidadAumento.Oro ? 1 : 0).CompareTo(x.calidad == CalidadAumento.Oro ? 1 : 0));
            var l3 = new List<DatosAumento>(de);
            foreach (var a in resto) if (l3.Count < 3) l3.Add(a);
            var elegidas = l3.GetRange(0, Mathf.Min(3, l3.Count));
            foreach (var a in elegidas) yaOfrecidos.Add(a);
            return elegidas;
        }

        /// <summary>Oferta n: los dos eligen de las mismas 3 (J1 primero).</summary>
        IEnumerator OfrecerAumento(int n)
        {
            if (pantallaAumentos == null || catalogoAumentos == null || catalogoAumentos.Length == 0) yield break;
            int total = OfertasTotales;
            var opciones = Opciones(n, CalidadDe(n, total));
            if (opciones.Count < 3) yield break;
            manoCartas.Activa = false;
            foreach (var e in peleas)
            {
                if (ModoPartida.Solo && e.jugador == 2) continue;
                if (EnLinea && e.jugador != Yo) continue; // el rival elige el suyo en su teléfono
                DatosAumento elegido = null;
                yield return pantallaAumentos.Elegir(e.jugador, opciones, n + 1, total, a => elegido = a);
                if (elegido != null) AplicarAumento(e, elegido);
                Refrescar();
            }
        }

        void AplicarAumento(Enfrentamiento e, DatosAumento a)
        {
            e.aumentos.Add(a);
            switch (a.id)
            {
                case "rapido": e.mana.Paso = 2; break;
                case "raawr": DarArsenal(e); break;
            }
        }

        /// <summary>RAAWRMERICA: la carta del Arsenal entra ya a la mano guardada (no se quema ni se descarta).</summary>
        void DarArsenal(Enfrentamiento e)
        {
            if (especiales == null) return;
            if (e == Actual) AsegurarArsenal(e);
            else manoCartas.Guardar(new List<CardView> { NuevaArsenal(e) }, Guardadas(e));
        }

        /// <summary>Al empezar el turno: Alcancía y Hechizos prohibidos.</summary>
        void AumentosAlEmpezarTurno(Enfrentamiento e)
        {
            if (e.Aumento("ahorro")) e.mana.SumarReserva(1);
            if (!e.Aumento("prohibidos") || cartasProhibidas == null || cartasProhibidas.Length < 6) return;
            // si el turno anterior no salió ninguno, este sale seguro (y con 30 % es uno de los grandes)
            bool seguro = e.prohibidoFallo;
            if (seguro || e.azar.NextDouble() < e.probProhibido)
            {
                bool grande = e.probProhibido >= ProhibidoTope || (seguro && e.azar.NextDouble() < 0.3);
                // los grandes: el 5 (85 %) o el 6, Cataclismo (15 %)
                int i = grande ? (e.azar.NextDouble() < 0.85 ? 4 : 5) : e.azar.Next(4);
                e.prohibidoFallo = false;
                var c = cartasProhibidas[i];
                if (c != null)
                {
                    manoCartas.Agregar(mazoInicializador.Crear(c));
                    if (panelEnemigo != null) panelEnemigo.Texto("¡HECHIZO PROHIBIDO!", PaletaUI.Violeta);
                }
                e.probProhibido = ProhibidoBase;
            }
            else
            {
                e.probProhibido = Mathf.Min(ProhibidoTope, e.probProhibido + ProhibidoPaso);
                e.prohibidoFallo = true;
            }
        }

        /// <summary>Todo o nada: jugar toda la mano o pasar sin jugar suma +20 % acumulable.</summary>
        void SumarTodoONada(Enfrentamiento e)
        {
            if (!e.Aumento("todo") || e.todoONada >= TodoONadaMax) return;
            e.todoONada++;
            if (panelEnemigo != null) panelEnemigo.Texto($"¡TODO O NADA! +{TodoONadaPct * e.todoONada:0} %", PaletaUI.Oro);
        }

        bool TiraCritico(Enfrentamiento e) => e.Aumento("critico") && e.azar.NextDouble() < ProbCritico;

        /// <summary>
        /// Una carta en uno o varios golpes: las armas reparten su daño en sus disparos; el primero
        /// cuenta en la cadena y el resto va como Ráfaga (no suma eslabones).
        /// </summary>
        void AgregarDisparos(List<CartaDano> l, CardView v, bool critico)
        {
            var d = ADano(v, critico);
            int n = Mathf.Max(1, v.Carta.disparos);
            if (n == 1) { l.Add(d); return; }
            double cada = d.valorBase / n;
            for (int i = 0; i < n; i++)
            {
                l.Add(new CartaDano
                {
                    nombre = $"{d.nombre} {i + 1}/{n}", valorBase = cada, fisico = d.fisico,
                    elementos = new List<string>(d.elementos), critico = d.critico, origen = v, rafaga = i > 0,
                });
            }
        }
    }
}
