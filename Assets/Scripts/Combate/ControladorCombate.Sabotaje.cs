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
        const int SabotajesEnMazo = 5;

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
            // en Solo no hay rival al que sabotear
            if (!ModoPartida.Solo && cartasSabotaje != null && cartasSabotaje.Length > 0)
            {
                var lista = new List<CartaSO>(cartasSabotaje);
                lista.RemoveAll(c => c == null);
                var rng = new System.Random(ModoPartida.Flujo("sabotajes"));
                for (int i = lista.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (lista[i], lista[k]) = (lista[k], lista[i]); }
                for (int i = 0; i < Mathf.Min(SabotajesEnMazo, lista.Count); i++) e.mazo.Add(lista[i]);
            }
            if (!ModoPartida.Solo && cartasRespuesta != null) foreach (var c in cartasRespuesta) if (c != null) e.mazo.Add(c);
            e.Barajar(e.mazo);
        }

        int ColocadosPor(Enfrentamiento lado, int jugador) => lado.sabotajes.FindAll(s => s.puestoPor == jugador).Count;

        /// <summary>Por qué no se puede colocar este sabotaje (null si se puede).</summary>
        string PuedeColocar(Enfrentamiento e, CardView v)
        {
            if (ocupado) return "Espera";
            if (!EnLinea && Rival.Terminado) return "El rival ya terminó su piso";
            if (e.colocoEsteTurno) return "Solo 1 sabotaje por turno";
            if (ColocadosPor(Rival, e.jugador) >= MaxBocaAbajo) return $"Máximo {MaxBocaAbajo} boca abajo";
            if (CostoSabotaje(e, v) > e.mana.Reserva) return "Se paga con la reserva";
            if (!EnLinea && v.Carta.sabotaje == TipoSabotaje.CargaSecreta && Guardadas(Rival).childCount == 0) return "El rival no tiene cartas guardadas";
            return null;
        }

        /// <summary>Los tríos de arcanos de sabotaje abaratan los sabotajes (nunca bajan de 0).</summary>
        int CostoSabotaje(Enfrentamiento e, CardView v) => Mathf.Max(0, CostoDe(v) - e.descuentoSabotaje);

        /// <summary>Carga secreta: se esconde en una carta al azar de la mano guardada del rival.</summary>
        string EsconderCarga(Enfrentamiento rival, System.Random azar)
        {
            // Antimagia del rival: la carga se pierde
            if (rival.sellado) { rival.sellado = false; return "sellado"; }
            var cartas = new List<CardView>();
            foreach (Transform t in Guardadas(rival))
                if (t.TryGetComponent<CardView>(out var v) && v.Carta != null && v.Carta.EsAtaque && string.IsNullOrEmpty(v.cargaSecreta)) cartas.Add(v);
            if (cartas.Count == 0) return null;
            var elegida = cartas[azar.Next(cartas.Count)];
            string[] tipos = { "cura", "barrera", "limpia" };
            elegida.cargaSecreta = tipos[azar.Next(tipos.Length)];
            return elegida.cargaSecreta;
        }

        static string TextoCarga(string c) => c == "cura" ? "cura a su bicho" : c == "barrera" ? "le da una Barrera" : "le limpia los debuffs";
        const string CargaSellada = "sellado";

        /// <summary>Al jugar una carta con carga: no daña, y la carga ayuda al bicho.</summary>
        IEnumerator DispararCargas(Enfrentamiento e, List<CardView> zona, List<CartaDano> cartas)
        {
            foreach (var v in zona)
            {
                if (v == null || string.IsNullOrEmpty(v.cargaSecreta)) continue;
                string carga = v.cargaSecreta;
                v.cargaSecreta = null;
                cartas.RemoveAll(d => ReferenceEquals(d.origen, v));
                Sonar("sabotaje");
                if (panelEnemigo != null) panelEnemigo.Texto("¡CARGA SECRETA!", PaletaUI.Rosa);
                yield return new WaitForSeconds(0.4f);
                switch (carga)
                {
                    case "cura":
                    {
                        int antes = e.vidaEnemigo;
                        e.vidaEnemigo = Mathf.Min(e.enemigo.vida, e.vidaEnemigo + Mathf.Max(5, v.Carta.valorBase * 2));
                        if (panelEnemigo != null) yield return panelEnemigo.Curar(e.vidaEnemigo - antes, antes, e.vidaEnemigo, e.enemigo.vida);
                        break;
                    }
                    case "barrera": yield return Poner(e, "barrera"); break;
                    default:
                        e.estados.RemoveAll(x => x.datos != null && !x.datos.esBuff && !x.datos.enCartas);
                        if (panelEnemigo != null) { panelEnemigo.MostrarEstados(e.estados); panelEnemigo.Texto("¡SE LIMPIA!", PaletaUI.Menta); }
                        yield return new WaitForSeconds(0.5f);
                        break;
                }
                MostrarAviso($"{v.Carta.nombreCarta} llevaba una carga: {TextoCarga(carga)}");
                Refrescar();
            }
        }

        /// <summary>
        /// Antimagia (Rápida): destruye los sabotajes boca abajo de tu lado y las cargas secretas de
        /// tu mano, y te sella: el próximo sabotaje que se active contra ti se anula.
        /// </summary>
        IEnumerator Antimagia(Enfrentamiento e)
        {
            int quitados = e.sabotajes.Count;
            e.sabotajes.Clear();
            foreach (var v in manoCartas.CartasEnMano())
                if (!string.IsNullOrEmpty(v.cargaSecreta)) { v.cargaSecreta = null; quitados++; }
            e.sellado = true;
            Sonar("curar");
            yield return Aviso(quitados > 0 ? $"Destruye {quitados} sabotaje{(quitados > 1 ? "s" : "")} y te sella contra el próximo"
                : "Te sella: el próximo sabotaje contra ti se anula", "¡ANTIMAGIA!", PaletaUI.Menta, null, 16);
        }

        /// <summary>Arcano de sabotaje: pone gratis un sabotaje al azar boca abajo en el lado del rival.</summary>
        IEnumerator SabotajeGratis(Enfrentamiento e)
        {
            var rival = Rival;
            if ((!EnLinea && rival.Terminado) || cartasSabotaje == null || cartasSabotaje.Length == 0) yield break;
            var l = new List<CartaSO>(cartasSabotaje);
            l.RemoveAll(c => c == null || c.sabotaje == TipoSabotaje.CeboElemental);
            if (l.Count == 0) yield break;
            var carta = l[e.azar.Next(l.Count)];
            if (EnLinea) MandarSabotaje(carta, null);
            else if (carta.sabotaje == TipoSabotaje.CargaSecreta)
            {
                var c = EsconderCarga(rival, e.azar);
                if (c == null) yield break;
            }
            else rival.sabotajes.Add(new SabotajeColocado { carta = carta, puestoPor = e.jugador });
            Sonar("sabotaje");
            yield return Aviso($"{carta.nombreCarta} boca abajo en el lado de {Ajustes.NombreCorto(rival.jugador)}", "¡ARCANO DE SABOTAJE!", PaletaUI.Rosa, null, 16);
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

            e.mana.PagarConReserva(CostoSabotaje(e, vista));
            e.colocoEsteTurno = true;
            Sonar("sabotaje");
            string carga = null;
            if (EnLinea) MandarSabotaje(carta, elemento);
            else if (carta.sabotaje == TipoSabotaje.CargaSecreta) carga = EsconderCarga(Rival, e.azar);
            else Rival.sabotajes.Add(new SabotajeColocado { carta = carta, puestoPor = e.jugador, elemento = elemento });
            marcadas.Remove(vista);
            e.descarte.Add(carta);
            manoCartas.Descartar(vista);
            if (p != null)
            {
                int ok = 0;
                string pie = EnLinea
                    ? (carta.sabotaje == TipoSabotaje.CargaSecreta
                        ? $"Se esconde en una carta guardada de {Ajustes.NombreCorto(Rival.jugador)}. No sabrá cuál es."
                        : $"{Ajustes.NombreCorto(Rival.jugador)} lo tiene boca abajo en su pantalla, pero no sabe cuál es.")
                    : carga == CargaSellada
                    ? $"La Antimagia de {Ajustes.NombreCorto(Rival.jugador)} la anuló."
                    : carga != null
                    ? $"Escondida en una carta de {Ajustes.NombreCorto(Rival.jugador)}: si la juega, {TextoCarga(carga)}. No sabrá cuál es."
                    : $"{Ajustes.NombreCorto(Rival.jugador)} verá que tiene {Rival.sabotajes.Count} boca abajo, pero no cuál.";
                yield return p.Mostrar(carga == CargaSellada ? "¡SELLADO!" : carga != null ? "CARGA ESCONDIDA" : "SABOTAJE COLOCADO",
                    carga != null ? "En la mano del rival" : $"Boca abajo en el lado de {Ajustes.NombreCorto(Rival.jugador)}",
                    $"{carta.nombreCarta}{(elemento != null ? " (" + catalogo.Nombre(elemento) + ")" : "")}\n{carta.descripcion}\n\n" + pie,
                    mazoInicializador.Crear(carta), new List<(string, Color)> { ("Listo", PaletaUI.Oro) }, i => ok = i);
            }
            ocupado = false;
            Refrescar();
        }

        bool Cumple(SabotajeColocado s, Enfrentamiento e, CondicionSabotaje cond, CartaSO carta)
        {
            switch (s.carta.sabotaje)
            {
                case TipoSabotaje.Niebla:
                case TipoSabotaje.Saqueo:
                case TipoSabotaje.ManoCorta:
                case TipoSabotaje.Inflacion:
                case TipoSabotaje.Avalancha:
                    return cond == CondicionSabotaje.EmpiezaTurno;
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
            if (e.sellado)
            {
                e.sellado = false;
                if (panelEnemigo != null) panelEnemigo.Texto("¡SELLADO!", PaletaUI.Menta);
                MostrarAviso($"Antimagia anuló {s.carta.nombreCarta}");
                yield return new WaitForSeconds(0.6f);
                manoCartas.Activa = estabaActiva;
                Refrescar();
                yield break;
            }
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
                    if (EnLinea) MandarSabotaje(s.carta, s.elemento);
                    else peleas[s.puestoPor - 1].sabotajes.Add(new SabotajeColocado { carta = s.carta, puestoPor = e.jugador, elemento = s.elemento });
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
                case TipoSabotaje.Saqueo:
                {
                    var mano = manoCartas.CartasEnMano().FindAll(v => !EsArsenal(v));
                    var quemar = new List<CardView>();
                    for (int i = 0; i < Mathf.Max(1, s.carta.cantidad) && mano.Count > 0; i++)
                    {
                        var v = mano[e.azar.Next(mano.Count)];
                        mano.Remove(v); quemar.Add(v);
                    }
                    if (quemar.Count > 0) QuemarCartas(e, quemar);
                    if (panelEnemigo != null) panelEnemigo.Texto($"SAQUEO: -{quemar.Count} CARTAS", PaletaUI.Rosa);
                    break;
                }
                case TipoSabotaje.ManoCorta:
                    e.capacidadMenos = Mathf.Max(1, s.carta.cantidad);
                    if (panelEnemigo != null) panelEnemigo.Texto($"MANO CORTA: MÁX. {CapacidadDe(e)}", PaletaUI.Rosa);
                    RevisarDesborde(e);
                    break;
                case TipoSabotaje.Inflacion:
                {
                    var d = EstadoPorId("inflacion");
                    var mano = manoCartas.CartasEnMano().FindAll(v => v.Carta != null && v.Carta.categoria != CategoriaCarta.Sabotaje);
                    for (int i = 0; i < Mathf.Max(1, s.carta.cantidad) && mano.Count > 0 && d != null; i++)
                    {
                        var v = mano[e.azar.Next(mano.Count)];
                        mano.Remove(v);
                        StartCoroutine(v.RecibirEstado(d, panelEnemigo != null ? panelEnemigo.EfectoDebuff : null));
                    }
                    if (panelEnemigo != null) panelEnemigo.Texto("INFLACIÓN: +1 DE COSTO", PaletaUI.Rosa);
                    break;
                }
                case TipoSabotaje.Avalancha:
                    if (panelEnemigo != null) panelEnemigo.Texto($"AVALANCHA: +{Mathf.Max(1, s.carta.cantidad)} CARTAS", PaletaUI.Rosa);
                    Robar(e, Mathf.Max(1, s.carta.cantidad));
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
