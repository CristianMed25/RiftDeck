using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RiftDeck.Combate.Motor;
using RiftDeck.UI;
using UnityEngine;

namespace RiftDeck.Combate
{
    /// <summary>
    /// Los aumentos prismáticos que traen cartas propias, sobre el motor nuevo (Fase 10b). Reusa
    /// ManoPoker, LluviaArsenal, Arcanos.asset y el arte de CartasEspeciales del combate viejo.
    /// - Póker: las cartas de ataque que se roban se vuelven cartas de póker (máx. 5 en la zona).
    ///   La mano arma un solo golpe: (fichas) × mult × FactorPoker, del tipo de los palos que puntúan.
    /// - Arsenal (RAAWR): cada arma jugada se guarda; con 5 o más, la carta Arsenal suelta la lluvia:
    ///   balas Perforante, misiles Impacto + Explosivo directo y, con las 6 distintas, nuclear Radiactivo.
    /// - Arcanos: uno por turno (máx. 5 guardados, cuestan 0). Solo: ×2 (A) a su familia en esa jugada
    ///   (maná: +2 de reserva). Tres: trío con +15 % permanente por carta (maná: +1 de reserva por turno).
    /// Las cartas generadas (póker, arcanos, Arsenal) no van al descarte: se crean de nuevo cada vez.
    /// </summary>
    public partial class ControladorCombate
    {
        [Header("Prismáticos con cartas (Fase 10b)")]
        [SerializeField] CartasEspeciales especiales;
        [SerializeField] ArcanosMayores arcanosMayores;
        [SerializeField] Material materialPrismatico;
        [SerializeField] LluviaArsenal lluviaArsenal;

        // Valores ajustados el 9 dic (provisionales). Las cartas normales hacen ~5.5 de daño por maná.
        // Póker ×0.3: una pareja rinde como cartas normales (~7/maná) y las manos altas premian
        // (trío ~50, color ~90, póker ~200). Arsenal: suma de sus armas ×1 (balas), ×1.5 (misiles), ×2.5 (nuclear).
        const double FactorPoker = 0.3;
        const double ArsenalBalas = 1, ArsenalMisiles = 1.5, ArsenalNuclear = 2.5;
        const int MaxPokerEnZona = 5;
        const float ProbComodin = 2f / 54f;
        const int ArmasParaArsenal = 5;
        const int MaxArcanosEnMano = 5, MaxTrios = 5;
        const double BonoTrio = 15, BonoArcanoSolo = 100;
        const string FamiliaSabotaje = "sabotaje";

        static readonly string[] ElementosArcano = { "fuego", "hielo", "rayo", "toxina", "luz", "oscuridad" };

        static bool Generada(CardView v) => v != null && (v.Datos.EsArcano || v.Datos.Es(DatosCarta.Poker) || v.Datos.Es(DatosCarta.Arsenal));

        // ---------------------------------------------------------------- crear cartas

        CardView NuevaVista() => Instantiate(mazoInicializador.Prefab);

        CardView NuevaPoker(Enfrentamiento e)
        {
            var usadas = new HashSet<int>();
            foreach (var c in manoCartas.CartasEnMano().Concat(manoCartas.CartasEnZona()))
                if (c.Datos.Es(DatosCarta.Poker)) usadas.Add(c.Datos.EsComodin ? -1 : c.Datos.palo * 13 + c.Datos.indice);
            var v = NuevaVista();
            if (!usadas.Contains(-1) && e.azar.NextDouble() < ProbComodin)
            {
                v.Bind(DatosCarta.Especial(DatosCarta.Poker, 0, "Comodín", 1, 0, ""), tiposDano,
                    especiales.contenidoComodin, especiales.marcoComodin, materialPrismatico, true);
                return v;
            }
            int rango, palo;
            do { rango = e.azar.Next(2, 15); palo = e.azar.Next(4); } while (usadas.Contains(palo * 13 + rango));
            string nombre = $"{CartasEspeciales.NombreRango(rango)} de {CartasEspeciales.NombresPalo[palo]}";
            v.Bind(DatosCarta.Especial(DatosCarta.Poker, rango, nombre, 1, CartasEspeciales.Fichas(rango),
                CartasEspeciales.TipoDePalo[palo], palo), tiposDano, especiales.Poker(rango, palo), null, null, true);
            return v;
        }

        CardView NuevoArcano(int indice)
        {
            var a = arcanosMayores.cartas[indice];
            var v = NuevaVista();
            v.Bind(DatosCarta.Arcano(indice, a.nombre, a.familia), tiposDano, a.arte);
            return v;
        }

        CardView NuevaArsenal(Enfrentamiento e)
        {
            var v = NuevaVista();
            v.Bind(DatosCarta.Especial(DatosCarta.Arsenal, 0, "Arsenal", 2, e.arsenal.Count, "impacto"), tiposDano,
                especiales.contenidoArsenal, especiales.marcoArsenal, materialPrismatico, true);
            return v;
        }

        /// <summary>Al robar: con Póker, una carta de ataque normal se cambia por una de póker.</summary>
        CardView VistaRobada(Enfrentamiento e, CartaSO c)
        {
            if (e.Aumento("poker") && especiales != null && c.EsAtaque && string.IsNullOrEmpty(c.especial))
            {
                e.descarte.Add(c); // sigue el ciclo del mazo
                return NuevaPoker(e);
            }
            return mazoInicializador.Crear(c);
        }

        /// <summary>Después de robar: vuelven los arcanos guardados y la carta del Arsenal.</summary>
        void AgregarPersistentes(Enfrentamiento e)
        {
            if (arcanosMayores != null) foreach (int i in e.arcanos) manoCartas.Agregar(NuevoArcano(i));
            if (e.arsenal.Count > 0 && especiales != null) manoCartas.Agregar(NuevaArsenal(e));
        }

        /// <summary>Un arcano por turno, distinto de los que ya tiene guardados.</summary>
        void DarArcano(Enfrentamiento e, bool aLaMano)
        {
            if (arcanosMayores == null || e.arcanos.Count >= MaxArcanosEnMano) return;
            var libres = new List<int>();
            for (int i = 0; i < arcanosMayores.cartas.Count; i++)
                if (!e.arcanos.Contains(i) && !(ModoPartida.Solo && arcanosMayores.cartas[i].familia == FamiliaSabotaje)) libres.Add(i);
            if (libres.Count == 0) return;
            int indice = libres[e.azar.Next(libres.Count)];
            e.arcanos.Add(indice);
            if (aLaMano) manoCartas.Agregar(NuevoArcano(indice));
        }

        void RenovarArsenal(Enfrentamiento e)
        {
            foreach (var v in manoCartas.CartasEnMano().Concat(manoCartas.CartasEnZona()).ToList())
                if (v.Datos.Es(DatosCarta.Arsenal)) manoCartas.Descartar(v);
            if (e.arsenal.Count > 0 && especiales != null) manoCartas.Agregar(NuevaArsenal(e));
        }

        // ---------------------------------------------------------------- reglas de la zona

        static int Contar(List<CardView> l, System.Func<CardView, bool> f) => l.Count(f);

        /// <summary>Por qué no se puede poner esta carta en la zona (null = se puede).</summary>
        string NoEntraEnZona(CardView v, Enfrentamiento e)
        {
            var zona = manoCartas.CartasEnZona();
            if (v.Datos.EsArcano && Contar(zona, c => c.Datos.EsArcano) >= 3) return "Máximo 3 arcanos";
            if (v.Datos.Es(DatosCarta.Poker) && Contar(zona, c => c.Datos.Es(DatosCarta.Poker)) >= MaxPokerEnZona) return "Máximo 5 cartas de póker";
            if (v.Datos.Es(DatosCarta.Arsenal) && e.arsenal.Count < ArmasParaArsenal) return $"El Arsenal necesita {ArmasParaArsenal} armas";
            return null;
        }

        /// <summary>Por qué no se puede jugar la zona (null = se puede).</summary>
        string NoSePuedeJugar(Enfrentamiento e)
        {
            int n = Contar(manoCartas.CartasEnZona(), c => c.Datos.EsArcano);
            if (n == 2) return "Pon 1 arcano o 3";
            if (n == 3 && e.trios >= MaxTrios) return "Ya tienes 5 tríos";
            return null;
        }

        // ---------------------------------------------------------------- daño

        /// <summary>Familias a las que aplica un bono de arcano (elemental = los 6 elementos).</summary>
        static IEnumerable<string> TiposDeFamilia(string familia) =>
            familia == "elemental" ? ElementosArcano : new[] { familia };

        /// <summary>Tríos (permanente) y un arcano solo en la zona (×2 a su familia en esta jugada).</summary>
        void SumarArcanos(Enfrentamiento e, JugadorDano j)
        {
            foreach (var par in e.bonoArcano)
                foreach (var t in TiposDeFamilia(par.Key))
                    j.amplificar[t] = (j.amplificar.TryGetValue(t, out var b) ? b : 0) + par.Value;
            var arcanos = manoCartas.CartasEnZona().FindAll(c => c.Datos.EsArcano);
            if (arcanos.Count != 1 || arcanos[0].Datos.tipo == ArcanosMayores.FamiliaMana || arcanos[0].Datos.tipo == FamiliaSabotaje) return;
            foreach (var t in TiposDeFamilia(arcanos[0].Datos.tipo))
                j.amplificar[t] = (j.amplificar.TryGetValue(t, out var b) ? b : 0) + BonoArcanoSolo;
        }

        /// <summary>La mano de póker de la zona como un solo golpe.</summary>
        CartaDano DanoPoker(List<CardView> poker, out string nombre)
        {
            var datos = poker.ConvertAll(v => v.Datos);
            var r = ManoPoker.Evaluar(datos);
            int fichas = r.fichasBase;
            var fisicos = new List<string>();
            bool fuego = false;
            foreach (int i in r.puntuan)
            {
                var c = r.como[i];
                fichas += CartasEspeciales.Fichas(c.indice);
                if (catalogo.EsFisico(c.tipo)) fisicos.Add(c.tipo); else fuego = true;
            }
            nombre = $"{r.nombre} · {fichas} x{r.mult}";
            int k = datos.FindIndex(c => c.EsComodin);
            if (k >= 0) nombre += $" · comodín = {CartasEspeciales.NombreRango(r.como[k].indice)} de {CartasEspeciales.NombresPalo[r.como[k].palo]}";
            var d = new CartaDano { nombre = r.nombre, valorBase = fichas * r.mult * FactorPoker, origen = poker[0] };
            if (fisicos.Count > 0) d.fisico = fisicos.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key;
            if (fuego) d.elementos.Add(CatalogoElementos.Fuego);
            return d;
        }

        /// <summary>La lluvia del Arsenal en golpes: balas, misiles o la bomba.</summary>
        void DanoArsenal(List<CartaDano> l, CardView v, Enfrentamiento e)
        {
            var nivel = LluviaArsenal.NivelDe(e.arsenal);
            double suma = e.arsenal.Sum(i => cartasArma != null && i - 1 < cartasArma.Length && cartasArma[i - 1] != null
                ? cartasArma[i - 1].valorBase : CartasEspeciales.Armas[i - 1].dano);
            if (nivel == LluviaArsenal.Nivel.Nuclear)
            {
                var bomba = new CartaDano { nombre = "Bomba nuclear", valorBase = suma * ArsenalNuclear, origen = v };
                bomba.elementos.Add(CatalogoElementos.Radiactivo);
                l.Add(bomba);
                return;
            }
            bool balas = nivel == LluviaArsenal.Nivel.Balas;
            int golpes = balas ? 6 : 3;
            double cada = suma * (balas ? ArsenalBalas : ArsenalMisiles) / golpes;
            for (int i = 0; i < golpes; i++)
            {
                var d = new CartaDano { nombre = (balas ? "Bala" : "Misil") + $" {i + 1}/{golpes}", valorBase = cada, origen = v, rafaga = i > 0 };
                if (balas) d.fisico = CatalogoElementos.Perforante;
                else { d.fisico = CatalogoElementos.Impacto; d.elementos.Add(CatalogoElementos.Explosivo); }
                l.Add(d);
            }
        }

        /// <summary>Las cartas generadas de la zona, en daño (el resto lo hace ZonaADano).</summary>
        void AgregarEspeciales(List<CartaDano> l, List<CardView> zona, Enfrentamiento e)
        {
            var poker = zona.FindAll(v => v != null && v.Datos.Es(DatosCarta.Poker));
            if (poker.Count > 0) l.Add(DanoPoker(poker, out _));
            var arsenal = zona.Find(v => v != null && v.Datos.Es(DatosCarta.Arsenal));
            if (arsenal != null && e.arsenal.Count >= ArmasParaArsenal) DanoArsenal(l, arsenal, e);
        }

        string VistaPoker(List<CardView> zona)
        {
            var poker = zona.FindAll(v => v.Datos.Es(DatosCarta.Poker));
            if (poker.Count == 0) return null;
            DanoPoker(poker, out var nombre);
            return nombre;
        }

        // ---------------------------------------------------------------- al jugar

        /// <summary>Antes de los golpes: la lluvia del Arsenal.</summary>
        IEnumerator AntesDeGolpes(Enfrentamiento e, List<CardView> zona)
        {
            if (!zona.Exists(v => v.Datos.Es(DatosCarta.Arsenal)) || e.arsenal.Count < ArmasParaArsenal) yield break;
            var nivel = LluviaArsenal.NivelDe(e.arsenal);
            if (panelEnemigo != null) panelEnemigo.Texto(LluviaArsenal.NombreDe(nivel), PaletaUI.Rojo);
            if (lluviaArsenal != null) yield return lluviaArsenal.Lanzar(nivel, e.arsenal.Count);
        }

        /// <summary>Después de los golpes: Arsenal, armas y arcanos jugados.</summary>
        IEnumerator DespuesDeJugar(Enfrentamiento e, List<CardView> zona)
        {
            bool cambio = false;
            if (zona.Exists(v => v.Datos.Es(DatosCarta.Arsenal))) { e.arsenal.Clear(); cambio = true; }
            if (cartasArma != null)
                foreach (var v in zona)
                {
                    int i = v.Carta != null ? System.Array.IndexOf(cartasArma, v.Carta) : -1;
                    if (i >= 0) { e.arsenal.Add(i + 1); cambio = true; }
                }
            if (cambio) RenovarArsenal(e);

            var arcanos = zona.FindAll(v => v.Datos.EsArcano);
            foreach (var a in arcanos) e.arcanos.Remove(a.Datos.arcano - 1);
            if (arcanos.Count == 1 && arcanos[0].Datos.tipo == FamiliaSabotaje) yield return SabotajeGratis(e);
            if (arcanos.Count == 1 && arcanos[0].Datos.tipo == ArcanosMayores.FamiliaMana)
            {
                e.mana.SumarReserva(2);
                if (panelEnemigo != null) panelEnemigo.Texto("+2 RESERVA", PaletaUI.Violeta);
            }
            if (arcanos.Count == 3) yield return FormarTrio(e, arcanos);
        }

        IEnumerator FormarTrio(Enfrentamiento e, List<CardView> trio)
        {
            e.trios++;
            var lineas = new List<string>();
            foreach (var a in trio)
            {
                string f = a.Datos.tipo;
                if (f == ArcanosMayores.FamiliaMana) e.manaArcano++;
                else if (f == FamiliaSabotaje) e.descuentoSabotaje++;
                else e.bonoArcano[f] = (e.bonoArcano.TryGetValue(f, out var b) ? b : 0) + BonoTrio;
            }
            if (e.manaArcano > 0) lineas.Add($"+{e.manaArcano} reserva por turno");
            if (e.descuentoSabotaje > 0) lineas.Add($"sabotajes -{e.descuentoSabotaje} de reserva");
            foreach (var par in e.bonoArcano) lineas.Add($"+{par.Value:0} % {par.Key}");
            yield return Aviso($"Trío arcano {e.trios}/{MaxTrios} · " + string.Join(" · ", lineas), "¡TRÍO ARCANO!", PaletaUI.Violeta, null, 16);
        }

        /// <summary>Al empezar el turno: el arcano del turno y la reserva de los tríos de maná.</summary>
        void PrismaticosAlEmpezarTurno(Enfrentamiento e)
        {
            if (!e.Aumento("arcanos")) return;
            DarArcano(e, true);
            if (e.manaArcano > 0) e.mana.SumarReserva(e.manaArcano);
        }

        /// <summary>Premio de RAAWR: al matar a su bicho, un arma al azar entra a su mazo.</summary>
        void PremioArma(Enfrentamiento e)
        {
            if (!e.Aumento("raawr") || cartasArma == null || cartasArma.Length == 0) return;
            var c = cartasArma[e.azar.Next(cartasArma.Length)];
            if (c != null) e.descarte.Add(c);
        }

        /// <summary>Línea corta para el HUD con lo que cuentan los aumentos.</summary>
        string EstadoPrismaticos(Enfrentamiento e)
        {
            var l = new List<string>();
            if (e.Aumento("raawr")) l.Add($"arsenal {e.arsenal.Count}/{ArmasParaArsenal}");
            if (e.Aumento("arcanos")) l.Add($"tríos {e.trios}/{MaxTrios}");
            return l.Count > 0 ? " · " + string.Join(" · ", l) : "";
        }

        string DescribirGenerada(CardView v, Enfrentamiento e)
        {
            var d = v.Datos;
            if (d.EsArcano)
            {
                bool mana = d.tipo == ArcanosMayores.FamiliaMana, sab = d.tipo == FamiliaSabotaje;
                return $"ARCANO · {d.nombre} ({d.tipo}) · cuesta 0\n" +
                       (mana ? "Solo: +2 de reserva. Trío: +1 de reserva por turno."
                        : sab ? "Solo: pone gratis un sabotaje al azar en el lado del rival.\nTrío: tus sabotajes cuestan 1 menos de reserva."
                        : $"Solo: ×2 al daño {d.tipo} de la jugada.\nTrío: +{BonoTrio:0} % permanente a su familia.") +
                       $"\nTríos {e.trios}/{MaxTrios}";
            }
            if (d.Es(DatosCarta.Arsenal))
            {
                var nombres = e.arsenal.Select(i => CartasEspeciales.Armas[i - 1].nombre.ToLowerInvariant());
                return $"ARSENAL · {e.arsenal.Count}/{ArmasParaArsenal} armas\n{string.Join(", ", nombres)}.\n" +
                       $"5: balas (perforante) · 7: misiles (explosivo)\nLas 6 distintas: bomba nuclear ({e.arsenal.Distinct().Count()}/6).";
            }
            if (d.EsComodin) return "COMODÍN · cuesta 1\nVale por la carta que mejor complete tu mano de póker.";
            return $"PÓKER · cuesta 1 · {d.dano} fichas\nPalo: {CartasEspeciales.NombresPalo[d.palo]} = {d.tipo}.\nArma la mejor mano (hasta 5 cartas).";
        }
    }
}
