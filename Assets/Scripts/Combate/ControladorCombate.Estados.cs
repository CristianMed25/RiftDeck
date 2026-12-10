using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using RiftDeck.Combate.Motor;
using RiftDeck.UI;

namespace RiftDeck.Combate
{
    /// <summary>
    /// Estados del bicho (Fase 6 recortada), efectos de los compuestos activos, turno del enemigo
    /// y el Caballero (bloqueo, ¡NO CAE!, Penitencia).
    /// </summary>
    public partial class ControladorCombate
    {
        /// <summary>Cada golpe seguido del mismo tipo suma esto a la probabilidad de su estado (1.º 15 %, 2.º 30 %…).</summary>
        const float ProbPorGolpe = 0.15f;
        const float Sangrado = 0.04f;
        const float ProbBloqueo = 0.5f;
        const int MaxBloqueosSeguidos = 2, EnfriamientoBloqueo = 2;
        const float FallaCeguera = 0.5f, FallaConfusion = 0.5f;
        const float Quemadura = 0.05f, Veneno = 0.04f;
        const float DetonacionExplosiva = 0.2f;

        DatosEstado EstadoPorId(string id)
        {
            if (catalogoEstados == null) return null;
            foreach (var d in catalogoEstados) if (d != null && d.id == id) return d;
            return null;
        }

        /// <summary>Pone el estado (o renueva sus turnos y suma una carga hasta su máximo).</summary>
        IEnumerator Poner(Enfrentamiento e, string id, bool animar = true)
        {
            var d = EstadoPorId(id);
            if (d == null) { Debug.LogWarning($"ControladorCombate: falta el estado '{id}' en el catálogo."); yield break; }
            var activo = e.Estado(id);
            if (activo == null)
            {
                activo = new EstadoActivo { datos = d, cargas = 1 };
                e.estados.Add(activo);
            }
            else activo.cargas = Mathf.Min(Mathf.Max(1, d.maxCargas), activo.cargas + 1);
            activo.turnos = d.turnos;
            if (e == Actual && panelEnemigo != null)
            {
                panelEnemigo.MostrarEstados(e.estados, activo);
                if (id == "escudo") panelEnemigo.MostrarEscudo(true);
                if (animar)
                {
                    panelEnemigo.Anunciar(d);
                    yield return panelEnemigo.Flechas(d.esBuff);
                }
            }
        }

        void Quitar(Enfrentamiento e, string id)
        {
            e.estados.RemoveAll(x => x.datos != null && x.datos.id == id);
            if (e == Actual && panelEnemigo != null)
            {
                panelEnemigo.MostrarEstados(e.estados);
                if (id == "escudo") panelEnemigo.MostrarEscudo(false);
            }
        }

        /// <summary>Lo que el motor quitó o gastó (Magnético, Radiante, Barrera) sale de los estados.</summary>
        void SincronizarDefensas(Enfrentamiento e, BichoDano b)
        {
            if (!b.escudo && e.Tiene("escudo")) Quitar(e, "escudo");
            if (!b.defensaMayor && e.Tiene("defensaMayor")) Quitar(e, "defensaMayor");
            var barrera = e.Estado("barrera");
            if (barrera != null)
            {
                if (b.barrera <= 0) Quitar(e, "barrera");
                else barrera.cargas = b.barrera;
            }
        }

        /// <summary>Efectos de los compuestos (seguros) y estados base de cada elemento (40 %).</summary>
        IEnumerator AplicarEfectos(Enfrentamiento e, ResultadoJugada res)
        {
            var puestos = new HashSet<string>();
            foreach (var comp in res.efectos)
            {
                if (comp == CatalogoElementos.Explosivo)
                {
                    yield return Poner(e, "explosiva");
                    if (e.Cargas("explosiva") >= 3)
                    {
                        Quitar(e, "explosiva");
                        int dano = Mathf.RoundToInt(e.enemigo.vida * DetonacionExplosiva);
                        int antes = e.vidaEnemigo;
                        e.vidaEnemigo = Mathf.Max(0, e.vidaEnemigo - dano);
                        SumarPuntos(e, Mathf.Min(dano, antes), CatalogoElementos.Fuego);
                        if (panelEnemigo != null)
                        {
                            panelEnemigo.Impacto(dano, PaletaUI.Oro, new Vector2(0, 0.2f), EnemyPanel.Efecto.ExplosionGrande);
                            panelEnemigo.Texto("¡DETONA!", PaletaUI.Oro);
                            panelEnemigo.MostrarVida(e.vidaEnemigo, e.enemigo.vida);
                        }
                        yield return new WaitForSeconds(0.6f);
                    }
                }
                else if (comp == CatalogoElementos.Radiactivo && Tira(e, e.enemigo.EsJefe ? 0.5f : 1f)) yield return Poner(e, "confusion");
                else if (comp == CatalogoElementos.Gas) { yield return Poner(e, "veneno"); puestos.Add("veneno"); }
                else if (comp == CatalogoElementos.Viral) yield return Poner(e, "viral");
                else if (comp == CatalogoElementos.Corrosivo) yield return Poner(e, "corrosion");
                else if (comp == CatalogoElementos.Destello) { yield return Poner(e, "ceguera"); puestos.Add("ceguera"); }
            }

            // racha: cada golpe (cada disparo cuenta) del mismo tipo que el anterior sube la probabilidad
            // de su estado; si sale, la racha vuelve a 0. Los compuestos ya aplicaron su efecto.
            foreach (var g in res.golpes)
            {
                if (g.cura || g.bloqueado || g.inmune || g.compuesto != null) continue;
                string tipo = g.principal ?? g.fisico;
                if (tipo == null) continue;
                if (tipo == e.rachaTipo) e.rachaCuenta++;
                else { e.rachaTipo = tipo; e.rachaCuenta = 1; }
                string id = EstadoBase(tipo);
                if (id == null || puestos.Contains(id) || !Tira(e, Mathf.Min(1f, ProbPorGolpe * e.rachaCuenta))) continue;
                e.rachaCuenta = 0;
                puestos.Add(id);
                if (id == "aturdido" && e.enemigo.nivel >= NivelEnemigo.Elite)
                {
                    if (panelEnemigo != null) panelEnemigo.Texto("¡NO SE ATURDE!", PaletaUI.Suave);
                    continue;
                }
                yield return Poner(e, id);
            }
            Refrescar();
        }

        /// <summary>Resistencia efectiva de un tipo, en % (la que usa el motor, con sus debuffs).</summary>
        static float PctEfectivo(BichoDano b, string id, ParametrosDano p)
        {
            double r = (b.res.TryGetValue(id, out var v) ? v : 0) - (b.imperil.TryGetValue(id, out var im) ? im : 0)
                - (b.enfermedad + b.maldicion) * p.enfermedad;
            if (id == "cortante" || id == "perforante" || id == "impacto") r -= b.corrosion * p.corrosion;
            return (float)r;
        }

        /// <summary>Estados del bicho con sus turnos, la racha y el imbuir del jugador, para el panel.</summary>
        /// <summary>
        /// Lista compacta para el panel ?: dos estados por línea, "Nombre xN · 3 t" (el detalle de
        /// cada uno sale al pasar el dedo por su ícono). Las resistencias que bajaron ya van en Oro
        /// en las casillas de arriba.
        /// </summary>
        string TextoEfectos(Enfrentamiento e)
        {
            var estados = new List<string>();
            foreach (var x in e.estados)
            {
                if (x.datos == null || x.datos.enCartas) continue;
                string color = ColorUtility.ToHtmlStringRGB(x.datos.esBuff ? PaletaUI.Menta : PaletaUI.Rosa);
                string cargas = x.cargas > 1 ? $" x{x.cargas}" : "";
                string dura = x.turnos <= 0 ? "siempre" : $"{x.turnos} t";
                estados.Add($"<color=#{color}>{x.datos.nombre}{cargas}</color> · {dura}");
            }
            var l = new List<string>();
            for (int i = 0; i < estados.Count; i += 2)
                l.Add(estados[i] + (i + 1 < estados.Count ? "<pos=50%>" + estados[i + 1] : ""));
            var racha = TextoRacha(e);
            if (racha != null) l.Add($"<color=#{ColorUtility.ToHtmlStringRGB(PaletaUI.Oro)}>{racha}</color>");
            if (e.imbuirTurnos > 0)
                l.Add($"<color=#{ColorUtility.ToHtmlStringRGB(PaletaUI.Violeta)}>{catalogo.Nombre(e.imbuirFisico)} imbuido en {catalogo.Nombre(e.imbuirElemento)}</color> · {(e.imbuirTurnos == 1 ? "este turno" : "2 t")}");
            return string.Join("\n", l);
        }

        void MostrarEfectosEnemigo(Enfrentamiento e)
        {
            if (panelEnemigo == null || e?.enemigo == null) return;
            var b = e.Bicho();
            panelEnemigo.MostrarEfectos(e.enemigo, tiposDano, id => PctEfectivo(b, id, parametros), TextoEfectos(e));
        }

        /// <summary>Texto de la racha para el panel de resistencias: "Fuego ×3 (45 %)".</summary>
        string TextoRacha(Enfrentamiento e)
        {
            if (string.IsNullOrEmpty(e.rachaTipo) || e.rachaCuenta <= 0 || EstadoBase(e.rachaTipo) == null) return null;
            var d = EstadoPorId(EstadoBase(e.rachaTipo));
            int pct = Mathf.RoundToInt(Mathf.Min(1f, ProbPorGolpe * (e.rachaCuenta + 1)) * 100);
            return $"Racha {catalogo.Nombre(e.rachaTipo)} ×{e.rachaCuenta}: {pct} % de {(d != null ? d.nombre : "estado")}";
        }

        static string EstadoBase(string elemento)
        {
            switch (elemento)
            {
                case CatalogoElementos.Fuego: return "quemadura";
                case CatalogoElementos.Hielo: return "vulnerable";   // Congelado: recibe +25 %
                case CatalogoElementos.Toxina: return "veneno";
                case CatalogoElementos.Luz: return "ceguera";
                case CatalogoElementos.Oscuridad: return "maldicion";
                case CatalogoElementos.Rayo: return "electrocutado";
                case CatalogoElementos.Cortante: return "sangrado";
                case CatalogoElementos.Perforante: return "perforado";
                case CatalogoElementos.Impacto: return "aturdido";
                default: return null;
            }
        }

        bool Tira(Enfrentamiento e, float prob) => e.azar.NextDouble() < prob;

        /// <summary>
        /// Turno del bicho contra el jugador que acaba de pasar: daño por turno (no mata), los
        /// estados se gastan y después ataca (o el Caballero se protege).
        /// </summary>
        const float CuraPatron = 0.10f;

        /// <summary>
        /// Elige y anuncia lo que hará el bicho al pasar este turno (Fase 8). El patrón sale de
        /// DatosEnemigo.habilidad: "bloqueo" (Caballero, 50 % se protege), "fuerte" (cada 3.er turno
        /// pega doble), "endurece" (cada 3.er turno gana Barrera) y "cura" (cada 3.er turno se cura 10 %).
        /// </summary>
        void DecidirIntencion(Enfrentamiento e)
        {
            int golpe = e.enemigo.ataque + (e.turno - 1) / 3;
            bool tercero = e.turno % 3 == 0;
            e.intencion = Intencion.Atacar;
            e.intencionValor = golpe;
            switch (e.enemigo.habilidad)
            {
                case "bloqueo":
                    // escudo como mucho 2 turnos seguidos; después, 2 turnos sin poder bloquear
                    if (e.enfriamientoBloqueo > 0) { e.enfriamientoBloqueo--; e.bloqueosSeguidos = 0; break; }
                    if (Tira(e, ProbBloqueo))
                    {
                        e.intencion = Intencion.Protegerse;
                        if (++e.bloqueosSeguidos >= MaxBloqueosSeguidos) { e.enfriamientoBloqueo = EnfriamientoBloqueo; e.bloqueosSeguidos = 0; }
                    }
                    else e.bloqueosSeguidos = 0;
                    break;
                case "fuerte": if (tercero) { e.intencion = Intencion.GolpeFuerte; e.intencionValor = golpe * 2; } break;
                case "endurece": if (tercero) e.intencion = Intencion.Endurecerse; break;
                case "cura":
                    if (tercero) { e.intencion = Intencion.Curarse; e.intencionValor = Mathf.Max(1, Mathf.RoundToInt(e.enemigo.vida * CuraPatron)); }
                    break;
            }
        }

        static (string, Color) TextoIntencion(Enfrentamiento e)
        {
            if (e.enemigo == null || e.turno == 0 || e.Terminado) return ("", Color.white);
            if (e.ocultoPorNiebla) return ("Intención: ???", PaletaUI.Suave);
            switch (e.intencion)
            {
                case Intencion.GolpeFuerte: return ($"Golpe fuerte -{e.intencionValor * PuntosPorGolpe} pts", PaletaUI.Rojo);
                case Intencion.Protegerse: return ("Se protegerá", PaletaUI.Azul);
                case Intencion.Endurecerse: return ("Se endurecerá", PaletaUI.Azul);
                case Intencion.Curarse: return ($"Se curará {e.intencionValor}", PaletaUI.Menta);
                default: return ($"Ataca -{e.intencionValor * PuntosPorGolpe} pts", PaletaUI.Rosa);
            }
        }

        IEnumerator TurnoEnemigo(Enfrentamiento e)
        {
            Sonar("enemigo");
            // daño por turno: % de la vida máxima × D (C7); nunca mata
            foreach (var (id, pct, tipo, color, efecto) in new[]
            {
                ("quemadura", Quemadura, CatalogoElementos.Fuego, PaletaUI.Rojo, EnemyPanel.Efecto.Fuego),
                ("veneno", Veneno, CatalogoElementos.Toxina, new Color(0.48f, 0.85f, 0.29f), EnemyPanel.Efecto.Explosion),
                ("sangrado", Sangrado, CatalogoElementos.Cortante, new Color(0.61f, 0.12f, 0.2f), EnemyPanel.Efecto.Bala),
            })
            {
                if (!e.Tiene(id) || e.vidaEnemigo <= 1) continue;
                int dano = Mathf.Min(e.vidaEnemigo - 1, MotorDano.DanoPorTurno(e.Bicho(), pct * 100 * e.Cargas(id), parametros));
                if (dano <= 0) continue;
                e.vidaEnemigo -= dano;
                SumarPuntos(e, dano, tipo);
                if (panelEnemigo != null)
                {
                    panelEnemigo.Impacto(dano, color, new Vector2(0, 0.3f), efecto);
                    panelEnemigo.MostrarVida(e.vidaEnemigo, e.enemigo.vida);
                }
                Refrescar();
                yield return new WaitForSeconds(0.5f);
            }
            yield return RevisarPenitencia(e);

            bool aturdido = e.Tiene("aturdido");
            // se gastan los turnos de los estados (0 = hasta el final del combate)
            foreach (var x in e.estados) if (x.turnos > 0) x.turnos--;
            e.estados.RemoveAll(x => x.datos.turnos > 0 && x.turnos <= 0);
            if (panelEnemigo != null) { panelEnemigo.MostrarEstados(e.estados); panelEnemigo.MostrarEscudo(e.Tiene("escudo")); }

            if (aturdido)
            {
                if (panelEnemigo != null) panelEnemigo.Texto("¡ATURDIDO! PIERDE SU TURNO", PaletaUI.Oro);
                yield return new WaitForSeconds(0.6f);
                yield break;
            }

            // acción: la intención anunciada al empezar el turno (Fase 8)
            switch (e.intencion)
            {
                case Intencion.Protegerse:
                    if (panelEnemigo != null) panelEnemigo.Actuar("bloqueo");
                    yield return Poner(e, "escudo");
                    yield return new WaitForSeconds(0.5f);
                    yield break;
                case Intencion.Endurecerse:
                    if (panelEnemigo != null) panelEnemigo.Texto("¡SE ENDURECE!", PaletaUI.Azul);
                    yield return Poner(e, "barrera");
                    yield return new WaitForSeconds(0.5f);
                    yield break;
                case Intencion.Curarse:
                {
                    int antes = e.vidaEnemigo;
                    e.vidaEnemigo = Mathf.Min(e.enemigo.vida, e.vidaEnemigo + e.intencionValor);
                    if (panelEnemigo != null) yield return panelEnemigo.Curar(e.vidaEnemigo - antes, antes, e.vidaEnemigo, e.enemigo.vida);
                    Refrescar();
                    yield break;
                }
            }

            if (panelEnemigo != null) panelEnemigo.Actuar("ataque");
            yield return new WaitForSeconds(0.35f);
            bool falla = false;
            if (e.Tiene("ceguera") && Tira(e, FallaCeguera)) falla = true;
            if (!falla && e.Tiene("confusion") && Tira(e, FallaConfusion)) { falla = true; Quitar(e, "confusion"); }
            if (falla)
            {
                if (panelEnemigo != null) panelEnemigo.Texto("¡FALLA!", PaletaUI.Suave);
                yield return new WaitForSeconds(0.5f);
                yield break;
            }
            // los jugadores no tienen vida: el golpe del bicho les quita puntos del piso (nunca baja de 0)
            int quitados = RestarPuntos(e, e.intencionValor * PuntosPorGolpe);
            if (panelEnemigo != null)
                panelEnemigo.Texto(quitados > 0 ? $"-{quitados} PTS a {Ajustes.NombreCorto(e.jugador)}" : $"{Ajustes.NombreCorto(e.jugador)} no tiene puntos que perder", PaletaUI.Rojo);
            Ajustes.Vibrar();
            Refrescar();
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>
        /// Caballero: la primera vez que llega a 0 se cura toda la vida y gana Defensa mayor hasta
        /// el final del combate ("¡NO CAE!"). La segunda vez sí muere.
        /// </summary>
        IEnumerator Levantarse(Enfrentamiento e)
        {
            e.seLevanto = true;
            yield return new WaitForSeconds(0.3f);
            int desde = Mathf.Max(0, e.vidaEnemigo);
            int hasta = Mathf.RoundToInt(e.enemigo.vida * e.enemigo.curaAlLevantarse);
            e.vidaEnemigo = hasta;
            if (panelEnemigo != null) yield return panelEnemigo.Curar(hasta - desde, desde, hasta, e.enemigo.vida);
            if (e.enemigo.estadoAlLevantarse != null) yield return Poner(e, e.enemigo.estadoAlLevantarse.id);
            string buff = e.enemigo.estadoAlLevantarse != null ? " y gana " + e.enemigo.estadoAlLevantarse.nombre : "";
            yield return Aviso($"{e.enemigo.nombre} se levanta{buff}", "¡NO CAE!", PaletaUI.Menta, null);
        }

        /// <summary>
        /// Penitencia (una sola vez): la primera vez que su vida baja a la mitad, todas las cartas
        /// de la mano cuestan +1 hasta el final del combate y vuelven cada turno hasta jugarlas.
        /// </summary>
        IEnumerator RevisarPenitencia(Enfrentamiento e)
        {
            var d = e.enemigo.estadoCartas;
            if (d == null || e.penitenciaLanzada || e.vidaEnemigo <= 0 || e.vidaEnemigo > e.enemigo.vida * e.enemigo.umbralEstadoCartas) yield break;
            e.penitenciaLanzada = true;
            var candidatas = manoCartas.CartasEnMano();
            if (e != Actual || candidatas.Count == 0) yield break;
            if (panelEnemigo != null) yield return panelEnemigo.Lanzar(d);
            foreach (var c in candidatas)
            {
                marcadas.Add(c);
                StartCoroutine(c.RecibirEstado(d, panelEnemigo != null ? panelEnemigo.EfectoDebuff : null));
                yield return new WaitForSeconds(0.15f);
            }
            yield return new WaitForSeconds(0.5f);
            MostrarAviso($"{d.nombre}: {candidatas.Count} cartas {d.resumen}");
            Refrescar();
        }
    }
}
