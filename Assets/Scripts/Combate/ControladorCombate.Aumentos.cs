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
        const int ArmasRaawr = 3;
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
            if (total == 1) return CalidadAumento.Oro;
            if (calidades == null)
            {
                var rng = new System.Random(ModoPartida.Flujo("calidades"));
                calidades = new List<CalidadAumento>();
                for (int i = 0; i < total - 1; i++) calidades.Add(i % 2 == 0 ? CalidadAumento.Plata : CalidadAumento.Oro);
                for (int i = calidades.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (calidades[i], calidades[k]) = (calidades[k], calidades[i]); }
                calidades.Add(CalidadAumento.Prismatico);
            }
            return calidades[Mathf.Clamp(n, 0, calidades.Count - 1)];
        }

        /// <summary>Las 3 opciones de la oferta n: de su calidad; si no alcanzan, se completan con oro.</summary>
        List<DatosAumento> Opciones(int n, CalidadAumento calidad)
        {
            var rng = new System.Random(ModoPartida.Flujo("aumentos") + n * 7919);
            var de = new List<DatosAumento>();
            var resto = new List<DatosAumento>();
            foreach (var a in catalogoAumentos)
                if (a != null) (a.calidad == calidad ? de : resto).Add(a);
            void Barajar(List<DatosAumento> l) { for (int i = l.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (l[i], l[k]) = (l[k], l[i]); } }
            Barajar(de); Barajar(resto);
            resto.Sort((x, y) => (y.calidad == CalidadAumento.Oro ? 1 : 0).CompareTo(x.calidad == CalidadAumento.Oro ? 1 : 0));
            var l3 = new List<DatosAumento>(de);
            foreach (var a in resto) if (l3.Count < 3) l3.Add(a);
            return l3.GetRange(0, Mathf.Min(3, l3.Count));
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
                case "raawr": AgregarArmas(e); break;
            }
        }

        /// <summary>RAAWRMERICA: 3 de las 6 armas al mazo (las mismas para los dos, por semilla).</summary>
        void AgregarArmas(Enfrentamiento e)
        {
            if (cartasArma == null) return;
            var l = new List<CartaSO>(cartasArma);
            l.RemoveAll(c => c == null);
            var rng = new System.Random(ModoPartida.Flujo("armas"));
            for (int i = l.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (l[i], l[k]) = (l[k], l[i]); }
            for (int i = 0; i < Mathf.Min(ArmasRaawr, l.Count); i++) e.mazo.Insert(e.barajador.Next(e.mazo.Count + 1), l[i]);
        }

        /// <summary>Al empezar el turno: Alcancía y Hechizos prohibidos.</summary>
        void AumentosAlEmpezarTurno(Enfrentamiento e)
        {
            if (e.Aumento("ahorro")) e.mana.SumarReserva(1);
            if (!e.Aumento("prohibidos") || cartasProhibidas == null || cartasProhibidas.Length < 6) return;
            if (e.azar.NextDouble() < e.probProhibido)
            {
                // en el tope sale uno de los grandes: el 5 (85 %) o el 6 (15 %)
                int i = e.probProhibido >= ProhibidoTope ? (e.azar.NextDouble() < 0.85 ? 4 : 5) : e.azar.Next(4);
                var c = cartasProhibidas[i];
                if (c != null)
                {
                    manoCartas.Agregar(mazoInicializador.Crear(c));
                    if (panelEnemigo != null) panelEnemigo.Texto("¡HECHIZO PROHIBIDO!", PaletaUI.Violeta);
                }
                e.probProhibido = ProhibidoBase;
            }
            else e.probProhibido = Mathf.Min(ProhibidoTope, e.probProhibido + ProhibidoPaso);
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
