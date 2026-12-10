using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RiftDeck.Combate.Motor
{
    /// <summary>
    /// Port a C# de elementos_de_comprension/motor_dano.js (§4.2 de PLAN_COMBATE):
    ///   Daño = redondear( B × C × F × R × X × A × D × K )
    /// C# puro: no conoce Unity, escenas ni cartas visuales. Los 38 ejemplos de formula.json
    /// son sus tests (Assets/Tests/EditMode).
    /// Reglas fijadas por el motor de referencia:
    /// - La cadena sube antes de calcular el golpe (el que repite elemento ya recibe el +0.2).
    /// - Un elemento absorbido cuenta con su resistencia de la tabla menos los imperils.
    /// - Amplificar usa los elementos del golpe; si no tiene, su tipo físico.
    /// - La fusión no toca la marca que ya había.
    /// - Una carta con dos elementos deja la marca del primero.
    /// </summary>
    public static class MotorDano
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static double R6(double x) => Math.Round(x * 1e6) / 1e6;

        /// <summary>Al entero más cercano, ,5 hacia arriba (AwayFromZero), sin ruido de coma flotante.</summary>
        public static int Redondear(double x) =>
            Math.Sign(x) * (int)Math.Round(Math.Abs(R6(x)), MidpointRounding.AwayFromZero);

        static string F(double x)
        {
            double v = R6(x);
            return v == Math.Floor(v) ? v.ToString("0", Inv) : (Math.Round(v * 1000) / 1000).ToString("0.###", Inv);
        }

        static string Pct(double x) => (x > 0 ? "+" : x < 0 ? "−" : "") + F(Math.Abs(x)) + " %";

        static double Num(Dictionary<string, double> d, string k) =>
            k != null && d != null && d.TryGetValue(k, out var v) ? v : 0;

        /// <summary>Daño por turno: % de la vida máxima × D. Nunca usa cadena, resistencia ni crítico (C7).</summary>
        public static int DanoPorTurno(BichoDano bicho, double porcentaje, ParametrosDano p)
        {
            double D = ValorD(bicho, p, out _);
            return Redondear(bicho.vidaMax * porcentaje / 100 * D);
        }

        public static double ValorD(BichoDano b, ParametrosDano p, out string txt)
        {
            var partes = new List<string>();
            double v = 1;
            if (p.dSumado)
            {
                if (b.defensaMayor) { v += p.defensaMayor; partes.Add("Defensa mayor " + F(p.defensaMayor)); }
                if (b.vulnerable) { v += p.vulnerable; partes.Add("Vulnerable +" + F(p.vulnerable)); }
                if (b.viral > 0) { v += p.viral * b.viral; partes.Add($"Viral ×{b.viral} +{F(p.viral * b.viral)}"); }
            }
            else
            {
                if (b.defensaMayor) { v *= 1 + p.defensaMayor; partes.Add("Defensa mayor ×" + F(1 + p.defensaMayor)); }
                if (b.vulnerable) { v *= 1 + p.vulnerable; partes.Add("Vulnerable ×" + F(1 + p.vulnerable)); }
                if (b.viral > 0) { v *= 1 + p.viral * b.viral; partes.Add($"Viral ×{b.viral} ×{F(1 + p.viral * b.viral)}"); }
            }
            double sin = v;
            v = Math.Min(p.dMax, Math.Max(p.dMin, v));
            txt = partes.Count == 0 ? "sin estados que cambien el daño" : $"D = {F(sin)}" + (sin != v ? $" → tope {F(v)}" : "") + " (" + string.Join(", ", partes) + ")";
            return v;
        }

        static double ResDe(string id, BichoDano b, ParametrosDano p, CatalogoElementos cat)
        {
            double enf = (b.enfermedad + b.maldicion) * p.enfermedad;
            if (cat.EsCompuesto(id) && !b.res.ContainsKey(id))
            {
                var c = cat.compuestos[id];
                return (ResDe(c.a, b, p, cat) + ResDe(c.b, b, p, cat)) / 2;
            }
            return Num(b.res, id) - Num(b.imperil, id) - enf;
        }

        static bool AbsorbeA(string id, BichoDano b, CatalogoElementos cat)
        {
            if (cat.EsCompuesto(id))
            {
                var c = cat.compuestos[id];
                return b.absorbe.Contains(id) || b.absorbe.Contains(c.a) || b.absorbe.Contains(c.b);
            }
            return b.absorbe.Contains(id);
        }

        static double BonoDe(string id, JugadorDano j, CatalogoElementos cat)
        {
            if (cat.EsCompuesto(id) && !j.amplificar.ContainsKey(id))
            {
                var c = cat.compuestos[id];
                return (Num(j.amplificar, c.a) + Num(j.amplificar, c.b)) / 2;
            }
            return Num(j.amplificar, id);
        }

        static List<string> QuitarDefensas(BichoDano b, string modo, bool bloqueado)
        {
            var q = new List<string>();
            if (bloqueado || modo == "una")
            {
                if (b.escudo) { b.escudo = false; q.Add("Escudo"); }
                else if (b.barrera > 0) { b.barrera--; q.Add("Barrera"); }
                else if (!bloqueado && b.defensaMayor) { b.defensaMayor = false; q.Add("Defensa mayor"); }
            }
            else if (modo == "todas")
            {
                if (b.escudo) { b.escudo = false; q.Add("Escudo"); }
                if (b.barrera > 0) { b.barrera = 0; q.Add("Barrera"); }
                if (b.defensaMayor) { b.defensaMayor = false; q.Add("Defensa mayor"); }
            }
            return q;
        }

        /// <summary>
        /// Resuelve la zona de izquierda a derecha. Modifica <paramref name="bicho"/> (vida, defensas
        /// quitadas) y <paramref name="cadena"/>; para una vista previa, pasa copias (Clonar).
        /// </summary>
        public static ResultadoJugada Calcular(IList<CartaDano> cartas, BichoDano bicho, JugadorDano jug,
            EstadoCadena cadena, ParametrosDano p, CatalogoElementos cat)
        {
            jug = jug ?? new JugadorDano();
            cadena = cadena ?? new EstadoCadena();
            p = p ?? new ParametrosDano();
            var res = new ResultadoJugada { vidaMax = bicho.vidaMax };

            // agrupar: las enlazadas forman una fusión (una Ráfaga nunca se enlaza)
            var grupos = new List<List<CartaDano>>();
            var actual = new List<CartaDano>();
            for (int i = 0; i < cartas.Count; i++)
            {
                actual.Add(cartas[i]);
                bool sigue = cartas[i].enlazar && !cartas[i].rafaga && i < cartas.Count - 1 && !cartas[i + 1].rafaga;
                if (!sigue) { grupos.Add(actual); actual = new List<CartaDano>(); }
            }

            foreach (var grupo in grupos)
            {
                var g = ResolverGrupo(grupo, bicho, jug, cadena, p, cat);
                res.golpes.Add(g);
                if (g.compuesto != null && !g.cura && !g.bloqueado) res.efectos.Add(g.compuesto);
            }
            foreach (var g in res.golpes)
            {
                if (g.valor > 0) res.dano += g.valor;
                else res.curacion -= g.valor;
            }
            res.vidaFinal = bicho.vida;
            return res;
        }

        static Golpe ResolverGrupo(List<CartaDano> grupo, BichoDano bicho, JugadorDano jug, EstadoCadena cad,
            ParametrosDano p, CatalogoElementos cat)
        {
            var g = new Golpe { cartas = grupo };
            bool fusion = g.fusion = grupo.Count > 1;
            bool rafaga = !fusion && grupo[0].rafaga;
            g.titulo = fusion
                ? "Fusión [" + string.Join(" + ", grupo.Select(c => $"{c.nombre} {F(c.valorBase)}")) + "]"
                : $"{grupo[0].nombre} {F(grupo[0].valorBase)}";
            List<string> ElemsCarta(CartaDano c)
            {
                var l = new List<string>(c.elementos ?? new List<string>());
                string imbuir = jug.imbuir ?? "";
                bool suFisico = string.IsNullOrEmpty(jug.imbuirFisico) || c.fisico == jug.imbuirFisico;
                if (!string.IsNullOrEmpty(c.fisico) && imbuir != "" && suFisico && !l.Contains(imbuir)) l.Add(imbuir);
                return l;
            }

            // Paso 1 · Elementos del golpe
            var E = new List<string>();
            double X = 1;
            bool reacciona = false;
            string marcaNueva = null, principal = null;
            string marca = rafaga ? null : cad.marca;
            if (!fusion)
            {
                var c = grupo[0];
                var todos = ElemsCarta(c);
                CatalogoElementos.Compuesto comp;
                // Imbuir: una carta física sin elemento que pega sobre una marca se la queda (la marca se
                // gasta y no reacciona). Desde ahí, las cartas de ese físico llevan ese elemento. 1 por turno.
                if (todos.Count == 0 && !string.IsNullOrEmpty(c.fisico) && marca != null && jug.puedeImbuir && !rafaga)
                {
                    g.imbuyeFisico = c.fisico;
                    g.imbuyeElemento = marca;
                    cad.marca = null;
                    marca = null;
                    jug.puedeImbuir = false;
                    jug.imbuir = g.imbuyeElemento;
                    jug.imbuirFisico = c.fisico;
                    g.pasos.Add($"{cat.Nombre(c.fisico)} absorbe la marca: queda imbuido de {cat.Nombre(g.imbuyeElemento)}.");
                }
                if (todos.Count == 1 && marca != null && todos[0] != marca && (comp = cat.CompuestoDe(todos[0], marca)) != null)
                {
                    E.Add(comp.Id); X = p.reaccion; reacciona = true;
                    g.pasos.Add($"Reacciona con la marca {cat.Nombre(marca)} → {comp.nombre} (×{F(X)}).");
                }
                else if (todos.Count >= 2 && !p.c12Promedio && (comp = cat.CompuestoDe(todos[0], todos[1])) != null)
                {
                    E.Add(comp.Id); E.AddRange(todos.Skip(2));
                    g.pasos.Add($"C12 = combinar: {cat.Nombre(todos[0])} + {cat.Nombre(todos[1])} → {comp.nombre}.");
                }
                else
                {
                    E.AddRange(todos);
                    if (todos.Count >= 2) g.pasos.Add("Dentro de la carta los elementos se promedian (C12).");
                }
                // un compuesto directo (aumentos y armas, Fase 10b) aplica su efecto pero no deja marca
                marcaNueva = todos.FirstOrDefault(x => !cat.EsCompuesto(x));
                principal = todos.Count > 0 ? todos[0] : null;
            }
            else
            {
                var todos = new List<string>();
                foreach (var c in grupo) foreach (var e in ElemsCarta(c)) if (!todos.Contains(e)) todos.Add(e);
                var comp = todos.Count >= 2 ? cat.CompuestoDe(todos[0], todos[1]) : null;
                if (comp != null)
                {
                    E.Add(comp.Id); E.AddRange(todos.Skip(2));
                    g.pasos.Add($"Fusión: {cat.Nombre(todos[0])} + {cat.Nombre(todos[1])} → {comp.nombre} (sin ×{F(p.reaccion)}, estado seguro).");
                }
                else E.AddRange(todos);
                principal = E.Count > 0 ? E[0] : null;
            }
            g.elementos = E;
            g.reacciona = reacciona;
            g.principal = principal;
            g.fisico = grupo.Select(c => c.fisico).FirstOrDefault(f => !string.IsNullOrEmpty(f));
            var compsE = E.Where(cat.EsCompuesto).ToList();
            g.compuesto = compsE.Count > 0 ? compsE[0] : null;
            foreach (var k in compsE)
            {
                double ex = cat.compuestos[k].extra;
                if (ex != 1) { X *= ex; g.pasos.Add($"{cat.Nombre(k)} multiplica su daño ×{F(ex)}."); }
            }
            g.pasos.Insert(0, "E = {" + (E.Count > 0 ? string.Join(", ", E.Select(cat.Nombre)) : "sin elementos") + "}");

            // C: la cadena sube antes del golpe (una Ráfaga no la toca)
            double C;
            if (rafaga) C = cad.hayAnterior ? cad.C : 1;
            else if (cad.hayAnterior)
            {
                bool repite = principal != null && principal == cad.prevElem;
                cad.C = Math.Min(p.cadenaTope, cad.C + p.cadenaPaso + (repite ? p.cadenaElemental : 0));
                C = cad.C;
                if (repite) g.pasos.Add($"Cadena elemental (repite {cat.Nombre(principal)}).");
            }
            else { cad.C = 1; C = 1; }

            // quitar defensas ANTES (C4)
            var quita = compsE.Where(k => cat.compuestos[k].quita != "").ToList();
            if (quita.Count > 0 && p.c4Antes)
                foreach (var k in quita)
                {
                    var q = QuitarDefensas(bicho, cat.compuestos[k].quita, false);
                    g.defensasQuitadas.AddRange(q);
                    g.pasos.Add($"{cat.Nombre(k)} quita defensas antes del golpe: {(q.Count > 0 ? string.Join(", ", q) : "no tenía")}.");
                }

            // Paso 2 · Absorción
            bool ignora = compsE.Any(k => cat.compuestos[k].ignora);
            bool cura = !ignora && E.Any(e => AbsorbeA(e, bicho, cat));
            if (cura) g.pasos.Add("¡ABSORBE! Todo el golpe lo cura.");
            else if (ignora && E.Any(e => AbsorbeA(e, bicho, cat))) g.pasos.Add("Ignora la absorción.");

            // Paso 3 · R
            double R;
            if (ignora) R = 1;
            else if (E.Count == 0) R = 1;
            else
            {
                double avg = E.Select(e => ResDe(e, bicho, p, cat)).Average();
                if (avg >= 100) R = 0;
                else R = 1 - Math.Max(p.resMin, avg) / 100;
                g.pasos.Add(R == 0 ? "INMUNE: R = 0" : $"Resistencia {Pct(avg)} → R = {F(R)}");
            }
            g.inmune = R == 0;

            // F: defensa física o Espíritu
            double FDe(CartaDano c)
            {
                if (!string.IsNullOrEmpty(c.fisico))
                {
                    double r = Num(bicho.res, c.fisico) - Num(bicho.imperil, c.fisico)
                        - bicho.corrosion * p.corrosion - (bicho.enfermedad + bicho.maldicion) * p.enfermedad;
                    return Math.Min(1 - p.resMin / 100, Math.Max(0, 1 - r / 100));
                }
                return Math.Max(0, 1 - bicho.espiritu / 100);
            }
            double Fv = grupo.Select(FDe).Average();

            // A
            var tiposA = E.Count > 0 ? E : grupo.Select(c => c.fisico).Where(f => !string.IsNullOrEmpty(f)).Distinct().ToList();
            double buff = 0;
            if (tiposA.Count > 0)
            {
                var bonos = tiposA.Select(t => BonoDe(t, jug, cat)).ToList();
                buff = p.c10Promedio ? bonos.Average() : bonos.Max();
            }
            double especialista = (R > 1 || Fv > 1) ? jug.contraDebil : 0;
            if (especialista > 0) g.pasos.Add($"Especialista: +{F(especialista)} % contra su debilidad.");
            double A = Math.Min(p.ampTope, 1 + (buff + jug.campos + especialista) / 100);

            double D = ValorD(bicho, p, out var dTxt);
            double K = grupo.Any(c => c.critico) ? 2 : 1;
            double B = grupo.Sum(c => c.valorBase);
            g.factores = new Factores { B = B, C = C, F = Fv, R = R, X = X, A = A, D = D, K = K };

            double bruto = B * C * Fv * R * X * A * D * K;
            int n = Redondear(bruto);
            g.bruto = bruto;
            g.pasos.Add($"{F(B)} × C {F(C)} × F {F(Fv)} × R {F(R)} × X {F(X)} × A {F(A)} × D {F(D)} × K {F(K)} = {F(bruto)} → {n}");
            if (R > 0 && bruto > 0 && n < 1) n = 1;

            bool bloqueado = false;
            if (!cura)
            {
                int tope = (int)Math.Floor(bicho.vidaMax * p.topeJefe);
                if (bicho.jefe && p.topeJefeActivo && n > tope) { n = tope; g.pasos.Add($"Tope contra jefes: {tope}."); }
                if (n > 0 && bicho.escudo) { bloqueado = true; n = 0; g.pasos.Add("Escudo: el golpe hace 0."); }
                else if (n > 0 && bicho.barrera > 0) { bloqueado = true; bicho.barrera--; n = 0; g.pasos.Add("Barrera: el golpe hace 0 y se gasta."); }
            }
            g.bloqueado = bloqueado;

            if (quita.Count > 0 && !p.c4Antes)
                foreach (var k in quita) g.defensasQuitadas.AddRange(QuitarDefensas(bicho, cat.compuestos[k].quita, bloqueado));

            // Paso 6 · marca y cadena
            if (cura)
            {
                bicho.vida = Math.Min(bicho.vidaMax, bicho.vida + n);
                if (!rafaga)
                {
                    if (p.c6) { cad.Reiniciar(); g.pasos.Add("Golpe absorbido: la cadena se corta (C6)."); }
                    else { cad.hayAnterior = true; cad.prevElem = principal; cad.eslabones++; }
                }
            }
            else
            {
                bicho.vida = Math.Max(0, bicho.vida - n);
                if (!rafaga)
                {
                    if (!fusion && marcaNueva != null && (R > 0 || p.c3)) cad.marca = marcaNueva;
                    cad.hayAnterior = true; cad.prevElem = principal; cad.eslabones++;
                }
            }
            g.cura = cura;
            g.valor = cura ? -n : n;
            g.vidaDespues = bicho.vida;
            return g;
        }
    }
}
