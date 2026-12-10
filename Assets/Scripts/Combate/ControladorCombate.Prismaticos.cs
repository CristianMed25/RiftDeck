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
    /// - Arsenal (RAAWR): la carta del Arsenal está en la mano desde que se elige el aumento y no se
    ///   quema. Llega 1 arma por turno; jugar un arma la CARGA al Arsenal (paga su costo, no pega sola).
    ///   El Arsenal dispara todas las armas cargadas, cada una con sus disparos, y se vacía:
    ///   1–4 armas ×1, 5+ lluvia de balas ×1.25, 7+ misiles ×1.5 y las 6 distintas, bomba nuclear ×2.5.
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
        const double ArsenalBalas = 1.25, ArsenalMisiles = 1.5, ArsenalNuclear = 2.5;
        const int MaxPokerEnZona = 5;
        const float ProbComodin = 2f / 54f;
        /// <summary>Desde cuántas armas cargadas cae la lluvia de balas (antes era el mínimo para dispararlo).</summary>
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

        /// <summary>La carta del Arsenal se queda; solo se repinta con las armas cargadas.</summary>
        void RenovarArsenal(Enfrentamiento e)
        {
            if (especiales == null) return;
            var todas = manoCartas.CartasEnMano().Concat(manoCartas.CartasEnZona()).ToList();
            foreach (Transform t in Guardadas(e)) if (t.TryGetComponent<CardView>(out var g)) todas.Add(g);
            foreach (var v in todas)
                if (v.Datos.Es(DatosCarta.Arsenal))
                    v.Bind(DatosCarta.Especial(DatosCarta.Arsenal, 0, "Arsenal", 2, e.arsenal.Count, "impacto"), tiposDano,
                        especiales.contenidoArsenal, especiales.marcoArsenal, materialPrismatico, true);
        }

        static bool EsArsenal(CardView v) => v != null && v.Datos.Es(DatosCarta.Arsenal);

        bool EsArma(CardView v) => v != null && v.Carta != null && cartasArma != null && System.Array.IndexOf(cartasArma, v.Carta) >= 0;

        /// <summary>Jugar un arma: paga su costo y se carga al Arsenal (no pega sola ni va al descarte).</summary>
        IEnumerator CargarArma(CardView vista)
        {
            var e = Actual;
            if (CostoDe(vista) > e.mana.Disponible - CostoZona()) { MostrarAviso("¡No te alcanza el maná!"); yield break; }
            ocupado = true;
            int deReserva = e.mana.Pagar(CostoDe(vista));
            if (deReserva > 0) e.usoReservaEsteTurno = true;
            e.jugoEsteTurno = true;
            marcadas.Remove(vista);
            e.arsenal.Add(System.Array.IndexOf(cartasArma, vista.Carta) + 1);
            Sonar("bala");
            manoCartas.Descartar(vista);
            RenovarArsenal(e);
            if (panelEnemigo != null) panelEnemigo.Texto($"ARSENAL {e.arsenal.Count}", PaletaUI.Oro);
            yield return new WaitForSeconds(0.3f);
            ocupado = false;
            Refrescar();
        }

        /// <summary>RAAWR: la carta del Arsenal siempre está en la mano (si se perdió, vuelve).</summary>
        void AsegurarArsenal(Enfrentamiento e)
        {
            if (especiales == null) return;
            if (manoCartas.CartasEnMano().Exists(EsArsenal) || manoCartas.CartasEnZona().Exists(EsArsenal)) return;
            manoCartas.Agregar(NuevaArsenal(e));
        }

        /// <summary>RAAWR: un arma al azar a la mano cada turno.</summary>
        void DarArma(Enfrentamiento e)
        {
            if (cartasArma == null || cartasArma.Length == 0) return;
            var c = cartasArma[e.azar.Next(cartasArma.Length)];
            if (c != null) manoCartas.Agregar(mazoInicializador.Crear(c));
        }

        // ---------------------------------------------------------------- reglas de la zona

        static int Contar(List<CardView> l, System.Func<CardView, bool> f) => l.Count(f);

        /// <summary>Por qué no se puede poner esta carta en la zona (null = se puede).</summary>
        string NoEntraEnZona(CardView v, Enfrentamiento e)
        {
            var zona = manoCartas.CartasEnZona();
            if (v.Datos.EsArcano && Contar(zona, c => c.Datos.EsArcano) >= 3) return "Máximo 3 arcanos";
            if (v.Datos.Es(DatosCarta.Poker) && Contar(zona, c => c.Datos.Es(DatosCarta.Poker)) >= MaxPokerEnZona) return "Máximo 5 cartas de póker";
            if (v.Datos.Es(DatosCarta.Arsenal) && e.arsenal.Count == 0) return "El Arsenal está vacío: juega armas para cargarlo";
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
        /// <summary>Multiplicador del Arsenal según cuántas armas tiene cargadas.</summary>
        static double MultArsenal(IReadOnlyCollection<int> armas) =>
            LluviaArsenal.NivelDe(armas) == LluviaArsenal.Nivel.Nuclear ? ArsenalNuclear
            : armas.Count >= 7 ? ArsenalMisiles : armas.Count >= ArmasParaArsenal ? ArsenalBalas : 1;

        /// <summary>El Arsenal dispara cada arma cargada con sus propios disparos (o la bomba, con las 6 distintas).</summary>
        void DanoArsenal(List<CartaDano> l, CardView v, Enfrentamiento e)
        {
            double mult = MultArsenal(e.arsenal);
            if (LluviaArsenal.NivelDe(e.arsenal) == LluviaArsenal.Nivel.Nuclear)
            {
                double suma = e.arsenal.Sum(i => cartasArma[i - 1].valorBase);
                var bomba = new CartaDano { nombre = "Bomba nuclear", valorBase = suma * mult, origen = v };
                bomba.elementos.Add(CatalogoElementos.Radiactivo);
                l.Add(bomba);
                return;
            }
            bool primero = true;
            foreach (int i in e.arsenal)
            {
                var arma = cartasArma[i - 1];
                var d = ADano(arma, v, false);
                int n = Mathf.Max(1, arma.disparos);
                for (int k = 0; k < n; k++)
                {
                    l.Add(new CartaDano
                    {
                        nombre = $"{arma.nombreCarta} {k + 1}/{n}", valorBase = arma.valorBase * mult / n, fisico = d.fisico,
                        elementos = new List<string>(d.elementos), origen = v, rafaga = !primero,
                    });
                    primero = false;
                }
            }
        }

        /// <summary>Las cartas generadas de la zona, en daño (el resto lo hace ZonaADano).</summary>
        void AgregarEspeciales(List<CartaDano> l, List<CardView> zona, Enfrentamiento e)
        {
            var poker = zona.FindAll(v => v != null && v.Datos.Es(DatosCarta.Poker));
            if (poker.Count > 0) l.Add(DanoPoker(poker, out _));
            var arsenal = zona.Find(v => v != null && v.Datos.Es(DatosCarta.Arsenal));
            if (arsenal != null && e.arsenal.Count > 0) DanoArsenal(l, arsenal, e);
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
            if (!zona.Exists(v => v.Datos.Es(DatosCarta.Arsenal)) || e.arsenal.Count == 0) yield break;
            var nivel = LluviaArsenal.NivelDe(e.arsenal);
            if (panelEnemigo != null) panelEnemigo.Texto(LluviaArsenal.NombreDe(nivel), PaletaUI.Rojo);
            if (lluviaArsenal != null) yield return lluviaArsenal.Lanzar(nivel, e.arsenal.Count);
        }

        /// <summary>Después de los golpes: Arsenal, armas y arcanos jugados.</summary>
        IEnumerator DespuesDeJugar(Enfrentamiento e, List<CardView> zona)
        {
            bool cambio = false;
            // el Arsenal disparó: se vacía y vuelve a la mano (no se gasta)
            var disparado = zona.Find(EsArsenal);
            if (disparado != null) { e.arsenal.Clear(); cambio = true; manoCartas.MoverAMano(disparado); }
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
            if (e.Aumento("raawr")) { AsegurarArsenal(e); DarArma(e); }
            if (!e.Aumento("arcanos")) return;
            DarArcano(e, true);
            if (e.manaArcano > 0) e.mana.SumarReserva(e.manaArcano);
        }

        /// <summary>Premio de RAAWR: al matar a su bicho, un arma al azar se carga gratis al Arsenal.</summary>
        void PremioArma(Enfrentamiento e)
        {
            if (!e.Aumento("raawr") || cartasArma == null || cartasArma.Length == 0) return;
            e.arsenal.Add(e.azar.Next(cartasArma.Length) + 1);
            RenovarArsenal(e);
        }

        /// <summary>Línea corta para el HUD con lo que cuentan los aumentos.</summary>
        string EstadoPrismaticos(Enfrentamiento e)
        {
            var l = new List<string>();
            if (e.Aumento("raawr")) l.Add($"arsenal {e.arsenal.Count}");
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
                string cargadas = e.arsenal.Count == 0 ? "Vacío: juega armas para cargarlo." : string.Join(", ", nombres) + $" (×{MultArsenal(e.arsenal):0.##}).";
                return $"ARSENAL · cuesta 2 · {e.arsenal.Count} armas cargadas · no se quema\n{cargadas}\n" +
                       $"Dispara todas. 5+: balas ×1.25 · 7+: misiles ×1.5\nLas 6 distintas: bomba nuclear ×2.5 ({e.arsenal.Distinct().Count()}/6).";
            }
            if (d.EsComodin) return "COMODÍN · cuesta 1\nVale por la carta que mejor complete tu mano de póker.";
            return $"PÓKER · cuesta 1 · {d.dano} fichas\nPalo: {CartasEspeciales.NombresPalo[d.palo]} = {d.tipo}.\nArma la mejor mano (hasta 5 cartas).";
        }
    }
}
