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
        const float ProbEstadoBase = 0.4f;
        const float ProbBloqueo = 0.5f;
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

            // estado base del elemento de cada golpe que pegó (sin compuesto)
            foreach (var g in res.golpes)
            {
                if (g.cura || g.bloqueado || g.inmune || g.compuesto != null || g.principal == null) continue;
                string id = EstadoBase(g.principal);
                if (id == null || puestos.Contains(id) || !Tira(e, ProbEstadoBase)) continue;
                puestos.Add(id);
                yield return Poner(e, id);
            }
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
                case "bloqueo": if (Tira(e, ProbBloqueo)) e.intencion = Intencion.Protegerse; break;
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
                case Intencion.GolpeFuerte: return ($"Golpe fuerte {e.intencionValor}", PaletaUI.Rojo);
                case Intencion.Protegerse: return ("Se protegerá", PaletaUI.Azul);
                case Intencion.Endurecerse: return ("Se endurecerá", PaletaUI.Azul);
                case Intencion.Curarse: return ($"Se curará {e.intencionValor}", PaletaUI.Menta);
                default: return ($"Ataca {e.intencionValor}", PaletaUI.Rosa);
            }
        }

        IEnumerator TurnoEnemigo(Enfrentamiento e)
        {
            // daño por turno: % de la vida máxima × D (C7); nunca mata
            foreach (var (id, pct) in new[] { ("quemadura", Quemadura), ("veneno", Veneno) })
            {
                if (!e.Tiene(id) || e.vidaEnemigo <= 1) continue;
                int dano = Mathf.Min(e.vidaEnemigo - 1, MotorDano.DanoPorTurno(e.Bicho(), pct * 100, parametros));
                if (dano <= 0) continue;
                e.vidaEnemigo -= dano;
                SumarPuntos(e, dano, id == "quemadura" ? CatalogoElementos.Fuego : CatalogoElementos.Toxina);
                if (panelEnemigo != null)
                {
                    panelEnemigo.Impacto(dano, id == "quemadura" ? PaletaUI.Rojo : new Color(0.48f, 0.85f, 0.29f), new Vector2(0, 0.3f),
                        id == "quemadura" ? EnemyPanel.Efecto.Fuego : EnemyPanel.Efecto.Explosion);
                    panelEnemigo.MostrarVida(e.vidaEnemigo, e.enemigo.vida);
                }
                Refrescar();
                yield return new WaitForSeconds(0.5f);
            }
            yield return RevisarPenitencia(e);

            // se gastan los turnos de los estados (0 = hasta el final del combate)
            foreach (var x in e.estados) if (x.turnos > 0) x.turnos--;
            e.estados.RemoveAll(x => x.datos.turnos > 0 && x.turnos <= 0);
            if (panelEnemigo != null) { panelEnemigo.MostrarEstados(e.estados); panelEnemigo.MostrarEscudo(e.Tiene("escudo")); }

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
            int golpe = e.intencionValor;
            e.vida = Mathf.Max(0, e.vida - golpe);
            if (panelEnemigo != null) panelEnemigo.Texto($"-{golpe} PV a {Ajustes.NombreCorto(e.jugador)}", PaletaUI.Rojo);
            Ajustes.Vibrar();
            Refrescar();
            yield return new WaitForSeconds(0.6f);
            if (e.vida <= 0)
            {
                e.noqueado = true;
                yield return Aviso($"{Ajustes.NombreCorto(e.jugador)} queda fuera de este piso", "¡NOQUEADO!", PaletaUI.Rojo, null);
            }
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
