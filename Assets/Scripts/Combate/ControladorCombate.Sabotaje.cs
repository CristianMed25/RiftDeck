using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using RiftDeck.Combate.Motor;
using RiftDeck.UI;

namespace RiftDeck.Combate
{
    public enum CondicionSabotaje { EmpiezaTurno, JuegaCarta, TresEslabones, GastaReserva, PasaSinJugar }

    /// <summary>
    /// Fase 11 (§6): velocidades, sabotajes boca abajo (trampas de Yu-Gi-Oh!) y la respuesta con
    /// una carta Rápida. El sabotaje lo coloca A en su turno, pagando con la reserva, en el lado
    /// de B; se activa en el turno de B, cuando B ya tiene el teléfono. B ve cuántos tiene encima
    /// pero no cuáles. Al activarse, el juego se detiene y B puede responder con UNA carta
    /// Rápida (Disipar o Reflejo), que se resuelve primero. No hay respuesta a la respuesta.
    /// </summary>
    public partial class ControladorCombate
    {
        public const int MaxBocaAbajo = 2;
        const int SabotajesEnMazo = 3;

        [Header("Sabotaje (Fase 11)")]
        [SerializeField] CartaSO[] cartasSabotaje;
        [SerializeField] CartaSO[] cartasRespuesta;

        PantallaSabotaje pantallaSabotaje;

        static readonly string[] Nucleo =
        {
            CatalogoElementos.Fuego, CatalogoElementos.Hielo, CatalogoElementos.Rayo,
            CatalogoElementos.Toxina, CatalogoElementos.Luz, CatalogoElementos.Oscuridad,
        };

        [Tooltip("VT323 Raster: el texto del sabotaje en grande (nítida a 25 y 50)")]
        [SerializeField] TMPro.TMP_FontAsset fuenteCuerpoSabotaje;

        PantallaSabotaje Pantalla()
        {
            if (pantallaSabotaje != null) return pantallaSabotaje;
            var canvas = GameObject.Find("Canvas");
            if (canvas == null || avisoJugador == null || botonJugar == null) return null;
            var molde = textoAviso != null ? textoAviso : avisoTexto;
            pantallaSabotaje = PantallaSabotaje.Crear(canvas.transform, avisoJugador, molde, botonJugar.gameObject, fuenteCuerpoSabotaje);
            return pantallaSabotaje;
        }

        /// <summary>Mazo: 3 sabotajes al azar de los 6 (los mismos para los dos) + las respuestas.</summary>
        void ArmarMazoSabotaje(Enfrentamiento e)
        {
            if (cartasSabotaje != null && cartasSabotaje.Length > 0)
            {
                var lista = new List<CartaSO>(cartasSabotaje);
                lista.RemoveAll(c => c == null);
                var rng = new System.Random(ModoPartida.Flujo("sabotajes"));
                for (int i = lista.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (lista[i], lista[k]) = (lista[k], lista[i]); }
                for (int i = 0; i < Mathf.Min(SabotajesEnMazo, lista.Count); i++) e.mazo.Add(lista[i]);
            }
            if (cartasRespuesta != null) foreach (var c in cartasRespuesta) if (c != null) e.mazo.Add(c);
            e.Barajar(e.mazo);
        }

        int ColocadosPor(Enfrentamiento lado, int jugador) => lado.sabotajes.FindAll(s => s.puestoPor == jugador).Count;

        /// <summary>Por qué no se puede colocar este sabotaje (null si se puede).</summary>
        string PuedeColocar(Enfrentamiento e, CardView v)
        {
            if (ocupado) return "Espera";
            if (Rival.Terminado) return "El rival ya terminó su piso";
            if (e.colocoEsteTurno) return "Solo 1 sabotaje por turno";
            if (ColocadosPor(Rival, e.jugador) >= MaxBocaAbajo) return $"Máximo {MaxBocaAbajo} boca abajo";
            if (CostoDe(v) > e.mana.Reserva) return "Se paga con la reserva";
            return null;
        }

        IEnumerator ColocarSabotaje(CardView vista)
        {
            var e = Actual;
            var motivo = PuedeColocar(e, vista);
            if (motivo != null) { MostrarAviso(motivo); yield break; }
            ocupado = true;
            manoCartas.Activa = false;
            var carta = vista.Carta;
            var p = Pantalla();

            // el Cebo pide el elemento al colocarlo (uno de los 6 del núcleo)
            string elemento = null;
            if (carta.sabotaje == TipoSabotaje.CeboElemental && p != null)
            {
                var ops = new List<(string, Color)>();
                foreach (var id in Nucleo) ops.Add((tiposDano?.Buscar(id)?.nombre ?? id, tiposDano != null ? tiposDano.ColorDe(id) : Color.white));
                ops.Add(("Cancelar", PaletaUI.Hueco));
                int k = -1;
                yield return p.Mostrar("CEBO ELEMENTAL", "Elige el elemento",
                    "La primera carta de ese elemento que juegue el rival curará a su bicho este turno.", null, ops, i => k = i);
                if (k < 0 || k >= Nucleo.Length) { ocupado = false; Refrescar(); yield break; }
                elemento = Nucleo[k];
            }

            e.mana.PagarConReserva(CostoDe(vista));
            e.colocoEsteTurno = true;
            Rival.sabotajes.Add(new SabotajeColocado { carta = carta, puestoPor = e.jugador, elemento = elemento });
            marcadas.Remove(vista);
            e.descarte.Add(carta);
            manoCartas.Descartar(vista);
            if (p != null)
            {
                int ok = 0;
                yield return p.Mostrar("SABOTAJE COLOCADO", $"Boca abajo en el lado de {Ajustes.NombreCorto(Rival.jugador)}",
                    $"{carta.nombreCarta}{(elemento != null ? " (" + catalogo.Nombre(elemento) + ")" : "")}\n{carta.descripcion}\n\n" +
                    $"{Ajustes.NombreCorto(Rival.jugador)} verá que tiene {Rival.sabotajes.Count} boca abajo, pero no cuál.",
                    mazoInicializador.Crear(carta), new List<(string, Color)> { ("Listo", PaletaUI.Oro) }, i => ok = i);
            }
            ocupado = false;
            Refrescar();
        }

        bool Cumple(SabotajeColocado s, Enfrentamiento e, CondicionSabotaje cond, CartaSO carta)
        {
            switch (s.carta.sabotaje)
            {
                case TipoSabotaje.Niebla: return cond == CondicionSabotaje.EmpiezaTurno;
                case TipoSabotaje.Rompecadenas: return cond == CondicionSabotaje.TresEslabones;
                case TipoSabotaje.Impuesto: return cond == CondicionSabotaje.GastaReserva;
                case TipoSabotaje.Panico: return cond == CondicionSabotaje.PasaSinJugar;
                case TipoSabotaje.EscudoPrestado:
                    return cond == CondicionSabotaje.JuegaCarta && carta != null && carta.EsAtaque && carta.velocidad == Velocidad.Lenta && carta.costo >= 4;
                case TipoSabotaje.CeboElemental:
                    if (cond != CondicionSabotaje.JuegaCarta || carta == null || !carta.EsAtaque || s.elemento == null) return false;
                    if (TiposDanoUtil.Id(carta.tipoDano) == s.elemento) return true;
                    if (carta.elementosExtra != null) foreach (var x in carta.elementosExtra) if (TiposDanoUtil.Id(x) == s.elemento) return true;
                    return false;
            }
            return false;
        }

        /// <summary>Revisa los sabotajes boca abajo de e para esta condición y resuelve los que se activan.</summary>
        IEnumerator RevisarSabotajes(Enfrentamiento e, CondicionSabotaje cond, CartaSO carta)
        {
            if (e.sabotajes.Count == 0) yield break;
            var activados = e.sabotajes.FindAll(s => Cumple(s, e, cond, carta));
            foreach (var s in activados)
            {
                e.sabotajes.Remove(s);
                yield return Activar(e, s);
            }
            if (activados.Count > 0) Refrescar();
        }

        /// <summary>Se detiene el juego, se voltea la carta y e puede responder con una carta Rápida.</summary>
        IEnumerator Activar(Enfrentamiento e, SabotajeColocado s)
        {
            bool estabaActiva = manoCartas.Activa;
            manoCartas.Activa = false;
            var p = Pantalla();
            // respuestas en la mano: Rápidas que alcancen
            var respuestas = new List<CardView>();
            int usado = CostoZona();
            foreach (var v in manoCartas.CartasEnMano())
                if (v.Carta != null && v.Carta.categoria == CategoriaCarta.Respuesta && v.Carta.velocidad == Velocidad.Rapida
                    && v.Carta.respuesta != TipoRespuesta.Prevision && CostoDe(v) <= e.mana.Disponible - usado)
                    respuestas.Add(v);

            int elegido = 0;
            if (p != null)
            {
                var ops = new List<(string, Color)>();
                foreach (var r in respuestas) ops.Add(($"{r.Carta.nombreCarta} ({CostoDe(r)})", PaletaUI.Menta));
                ops.Add(("Aceptar", PaletaUI.Rosa));
                string efecto = s.carta.descripcion + (s.elemento != null ? $"\nElemento: {catalogo.Nombre(s.elemento)}." : "");
                string ayuda = respuestas.Count > 0 ? "\n\nPuedes responder con UNA carta Rápida: se resuelve primero." : "\n\nNo tienes respuestas Rápidas.";
                yield return p.Mostrar("¡SABOTAJE!", $"{Ajustes.NombreCorto(s.puestoPor)} te lo dejó boca abajo",
                    s.carta.nombreCarta.ToUpperInvariant() + "\n" + efecto + ayuda, mazoInicializador.Crear(s.carta), ops, i => elegido = i);
            }
            else elegido = respuestas.Count;

            if (elegido < respuestas.Count)
            {
                // la respuesta se resuelve primero (cadena de Yu-Gi-Oh! de un solo nivel)
                var r = respuestas[elegido];
                int deReserva = e.mana.Pagar(CostoDe(r));
                if (deReserva > 0) e.usoReservaEsteTurno = true;
                e.descarte.Add(r.Carta);
                marcadas.Remove(r);
                manoCartas.Descartar(r);
                if (r.Carta.respuesta == TipoRespuesta.Reflejo)
                {
                    // vuelve boca abajo al lado de quien lo puso
                    var otro = peleas[s.puestoPor - 1];
                    otro.sabotajes.Add(new SabotajeColocado { carta = s.carta, puestoPor = e.jugador, elemento = s.elemento });
                    if (panelEnemigo != null) panelEnemigo.Texto("¡REFLEJADO!", PaletaUI.Menta);
                }
                else if (panelEnemigo != null) panelEnemigo.Texto("¡DISIPADO!", PaletaUI.Menta);
                yield return new WaitForSeconds(0.5f);
            }
            else yield return AplicarSabotaje(e, s);

            manoCartas.Activa = estabaActiva;
            Refrescar();
        }

        IEnumerator AplicarSabotaje(Enfrentamiento e, SabotajeColocado s)
        {
            switch (s.carta.sabotaje)
            {
                case TipoSabotaje.CeboElemental:
                    if (!e.absorbeTemporal.Contains(s.elemento)) e.absorbeTemporal.Add(s.elemento);
                    if (panelEnemigo != null) panelEnemigo.Texto($"ABSORBE {catalogo.Nombre(s.elemento).ToUpperInvariant()}", PaletaUI.Rosa);
                    break;
                case TipoSabotaje.Niebla:
                    e.ocultoPorNiebla = true;
                    if (panelEnemigo != null) { panelEnemigo.OcultarResistencias(true); panelEnemigo.Texto("NIEBLA", PaletaUI.Suave); }
                    break;
                case TipoSabotaje.Rompecadenas:
                    e.cadena.C = 1;
                    if (panelEnemigo != null) panelEnemigo.Texto("CADENA ROTA x1.0", PaletaUI.Rosa);
                    break;
                case TipoSabotaje.Impuesto:
                    e.mana.QuitarReserva(1);
                    if (panelEnemigo != null) panelEnemigo.Texto("-1 RESERVA", PaletaUI.Rosa);
                    break;
                case TipoSabotaje.EscudoPrestado:
                    yield return Poner(e, "barrera");
                    break;
                case TipoSabotaje.Panico:
                    // adaptación sin Tensión: su próximo turno empieza con 1 de maná menos
                    e.mana.Penalizacion = 1;
                    if (panelEnemigo != null) panelEnemigo.Texto("PÁNICO: -1 MANÁ", PaletaUI.Rosa);
                    break;
            }
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>Previsión (Ráfaga): mira tus sabotajes boca abajo en el lado del rival.</summary>
        IEnumerator JugarPrevision(CardView vista)
        {
            var e = Actual;
            if (CostoDe(vista) > e.mana.Disponible - CostoZona()) { MostrarAviso("¡No te alcanza el maná!"); yield break; }
            ocupado = true;
            manoCartas.Activa = false;
            e.mana.Pagar(CostoDe(vista));
            e.descarte.Add(vista.Carta);
            marcadas.Remove(vista);
            manoCartas.Descartar(vista);
            var mios = Rival.sabotajes.FindAll(x => x.puestoPor == e.jugador);
            var encima = e.sabotajes.Count;
            string lista = mios.Count == 0 ? "No tienes sabotajes boca abajo." : "";
            foreach (var m in mios) lista += $"· {m.carta.nombreCarta}{(m.elemento != null ? " (" + catalogo.Nombre(m.elemento) + ")" : "")}\n";
            lista += $"\nTú tienes {encima} boca abajo encima.";
            var p = Pantalla();
            if (p != null)
            {
                int ok = 0;
                yield return p.Mostrar("PREVISIÓN", $"Tus cartas en el lado de {Ajustes.NombreCorto(Rival.jugador)}", lista, null,
                    new List<(string, Color)> { ("Listo", PaletaUI.Oro) }, i => ok = i);
            }
            ocupado = false;
            Refrescar();
        }
    }
}
