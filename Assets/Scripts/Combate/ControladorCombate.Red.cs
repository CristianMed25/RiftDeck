using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using RiftDeck.Red;
using RiftDeck.UI;

namespace RiftDeck.Combate
{
    /// <summary>
    /// Combate en línea por pasos sincronizados (lockstep): los dos teléfonos corren la misma
    /// partida completa (mismo mazo, mismos bichos y el mismo azar, todo sale de la semilla de la
    /// sala) y solo viajan las decisiones de cada jugador. Cada teléfono manda las suyas y repite
    /// las del rival en el mismo orden, así que los dos llegan siempre al mismo estado.
    ///
    /// Mensajes ("tipo|datos"):
    ///  T|id|zona  tocó una carta que se juega sola (sabotaje, utilidad, arma, ráfaga, Previsión)
    ///  J|zona     JUGAR con esa zona          P|zona  PASAR TURNO
    ///  S|ids      cartas elegidas (x = canceló)   D|k  opción de un diálogo   A|k  aumento elegido
    /// "zona" son los id de las cartas de la zona en orden: mover cartas a la zona es solo local
    /// hasta que se juega. Antes de cada orden los dos ordenan la mano por id (ver ManoCartas.Ordenar).
    ///
    /// En el turno del rival su mano se ve boca abajo, los botones no responden y se ve su pelea.
    /// </summary>
    public partial class ControladorCombate
    {
        IServicioRed red;
        readonly Queue<string> recibidas = new Queue<string>();
        /// <summary>Se está repitiendo una orden del rival (no viene del dedo de este jugador).</summary>
        bool repitiendo;
        /// <summary>Una corrutina espera una decisión del rival (S, D o A).</summary>
        bool esperandoRival;
        bool rivalSeFue;

        bool EnLinea => ModoPartida.Jugadores == ModoJugadores.EnLinea && SesionOnline.Activa;
        int Yo => SesionOnline.MiIndice;
        /// <summary>Esta decisión la toma alguien en este teléfono (fuera de línea, siempre).</summary>
        bool EsMio(int jugador) => !EnLinea || jugador == Yo;
        bool TurnoMio => EsMio(Activo);
        /// <summary>El toque viene del jugador de este teléfono pero no le toca: se ignora.</summary>
        bool ToqueAjeno => EnLinea && !TurnoMio && !repitiendo;

        void IniciarRed()
        {
            CardView.ReiniciarIds();
            ManoCartas.OrdenPorId = EnLinea;
            if (!EnLinea) return;
            red = ServicioRedFirebase.Obtener();
            red.OnAccionRecibida += AlRecibir;
            red.OnJugadorSale += AlIrseRival;
            red.OnDesconectado += AlDesconectarse;
        }

        void CerrarRed()
        {
            if (red == null) return;
            red.OnAccionRecibida -= AlRecibir;
            red.OnJugadorSale -= AlIrseRival;
            red.OnDesconectado -= AlDesconectarse;
            // si se sale a mitad, se cierra la sala y el rival se entera; si terminó, la cierra
            // Resultados al salir (así los nombres de la sala siguen ahí)
            if (partida == null || !partida.PartidaTerminada) red.Cancelar();
            red = null;
        }

        void AlRecibir(byte[] datos)
        {
            if (datos == null) return;
            var m = Encoding.UTF8.GetString(datos);
            Debug.Log($"[Red] <- {m}");
            recibidas.Enqueue(m);
        }

        void AlIrseRival() => Abandono("Tu rival salió de la partida");
        void AlDesconectarse(string motivo) => Abandono("Se perdió la conexión");

        void Abandono(string texto)
        {
            if (rivalSeFue || partida == null || partida.PartidaTerminada) return;
            rivalSeFue = true;
            StopAllCoroutines();
            StartCoroutine(VolverAlMenu(texto));
        }

        IEnumerator VolverAlMenu(string texto)
        {
            ocupado = true;
            manoCartas.Activa = false;
            yield return Aviso(texto, "FIN DEL DUELO", PaletaUI.Rosa, null, 24);
            yield return new WaitForSeconds(1f);
            SceneManager.LoadScene("Menu");
        }

        // ---------------------------------------------------------------- enviar

        void Enviar(char tipo, string datos)
        {
            if (red == null || !EnLinea) return;
            Debug.Log($"[Red] -> {tipo}|{datos}");
            red.EnviarAccion(Encoding.UTF8.GetBytes(tipo + "|" + datos));
        }

        /// <summary>
        /// Resumen del estado al empezar cada turno, para comparar los registros de los dos teléfonos:
        /// si alguna vez difieren, las partidas se separaron (desincronización).
        /// </summary>
        void RegistrarHuella()
        {
            if (!EnLinea) return;
            var sb = new StringBuilder($"[Red] huella piso {piso} J{Activo}");
            foreach (var e in peleas)
            {
                var guardadas = new List<int>();
                foreach (Transform t in Guardadas(e)) if (t.TryGetComponent<CardView>(out var g)) guardadas.Add(g.IdRed);
                sb.Append($" | J{e.jugador} t{e.turno} pts{e.puntosPiso} vida{e.vidaEnemigo} mana{e.mana.Mana}/{e.mana.Maximo}+{e.mana.Reserva}")
                  .Append($" mazo{e.mazo.Count} desc{e.descarte.Count} sab{e.sabotajes.Count} est{e.estados.Count} g[{string.Join(",", guardadas)}]");
            }
            sb.Append($" | mano[{Ids(manoCartas.CartasEnMano())}]");
            Debug.Log(sb.ToString());
        }

        static string Ids(IEnumerable<CardView> cartas) => string.Join(",", cartas.Where(v => v != null).Select(v => v.IdRed));

        static List<int> LeerIds(string s)
        {
            var l = new List<int>();
            if (string.IsNullOrEmpty(s)) return l;
            foreach (var p in s.Split(',')) if (int.TryParse(p, out int n)) l.Add(n);
            return l;
        }

        /// <summary>Orden local que cambia la partida: ordena la mano y la manda (solo en mi turno).</summary>
        void MandarOrden(char tipo, CardView carta = null)
        {
            if (!EnLinea || !TurnoMio || repitiendo) return;
            var zona = Ids(manoCartas.CartasEnZona());
            manoCartas.Ordenar(LeerIds(zona));
            Enviar(tipo, carta != null ? $"{carta.IdRed}|{zona}" : zona);
        }

        // ---------------------------------------------------------------- repetir lo del rival

        void Update()
        {
            if (!EnLinea || rivalSeFue || recibidas.Count == 0) return;
            if (ocupado || Seleccionando || esperandoRival || partida == null || partida.PartidaTerminada || TurnoMio) return;
            string m = recibidas.Peek();
            char tipo = m[0];
            // S, D y A las consume la corrutina que las espera
            if (tipo != 'T' && tipo != 'J' && tipo != 'P') return;
            recibidas.Dequeue();
            var partes = m.Split('|');
            repitiendo = true;
            try
            {
                switch (tipo)
                {
                    case 'T':
                        PonerZona(partes.Length > 2 ? partes[2] : "");
                        var v = BuscarCarta(int.Parse(partes[1]));
                        if (v != null) AlElegirCarta(v);
                        else Debug.LogWarning($"[Red] no encuentro la carta {partes[1]}");
                        break;
                    case 'J': PonerZona(partes[1]); AlJugar(); break;
                    case 'P': PonerZona(partes[1]); SaltarTurno(); break;
                }
            }
            finally { repitiendo = false; }
        }

        /// <summary>Deja la zona como la tenía el rival al dar la orden (y la mano ordenada por id).</summary>
        void PonerZona(string zona)
        {
            var ids = LeerIds(zona);
            foreach (var v in manoCartas.CartasEnZona()) if (!ids.Contains(v.IdRed)) manoCartas.MoverAMano(v);
            foreach (int id in ids)
            {
                var v = BuscarCarta(id);
                if (v != null && !manoCartas.EnZona(v)) manoCartas.MoverAZona(v);
            }
            manoCartas.Ordenar(ids);
            Refrescar();
        }

        CardView BuscarCarta(int id)
        {
            foreach (var v in manoCartas.CartasEnMano()) if (v.IdRed == id) return v;
            foreach (var v in manoCartas.CartasEnZona()) if (v.IdRed == id) return v;
            foreach (var e in peleas)
                foreach (Transform t in Guardadas(e))
                    if (t.TryGetComponent<CardView>(out var g) && g.IdRed == id) return g;
            return null;
        }

        /// <summary>Espera el próximo mensaje de este tipo del rival (las decisiones van en orden).</summary>
        IEnumerator EsperarRival(char tipo, Action<string> fin)
        {
            esperandoRival = true;
            while (!rivalSeFue && !(recibidas.Count > 0 && recibidas.Peek()[0] == tipo)) yield return null;
            esperandoRival = false;
            if (rivalSeFue) yield break;
            string m = recibidas.Dequeue();
            fin(m.Length > 2 ? m.Substring(2) : "");
        }

        /// <summary>
        /// Una decisión de un diálogo: si es de este teléfono se muestra y se manda la opción; si es
        /// del rival no se muestra nada (es información suya) y se espera su respuesta.
        /// </summary>
        IEnumerator Decidir(int jugador, Func<Action<int>, IEnumerator> mostrar, Action<int> fin)
        {
            if (EsMio(jugador))
            {
                int k = -1;
                yield return mostrar(i => k = i);
                if (EnLinea) Enviar('D', k.ToString());
                fin(k);
                yield break;
            }
            string m = null;
            yield return EsperarRival('D', x => m = x);
            fin(int.TryParse(m, out int r) ? r : -1);
        }

        /// <summary>El rival elige qué cartas quemar: se espera su lista.</summary>
        IEnumerator SeleccionDelRival()
        {
            MostrarAvisoFijo($"{Ajustes.NombreCorto(Activo)} elige cartas…");
            string m = null;
            yield return EsperarRival('S', x => m = x);
            if (m == null || m == "x") { CancelarSeleccion(); yield break; }
            var elegidas = new List<CardView>();
            foreach (int id in LeerIds(m)) { var v = BuscarCarta(id); if (v != null) elegidas.Add(v); }
            var fin = alTerminarSeleccion;
            seleccion = null;
            alTerminarSeleccion = null;
            fin?.Invoke(elegidas);
        }

        /// <summary>En línea, el aumento del rival llega por la red; el mío se manda.</summary>
        IEnumerator ElegirAumento(Enfrentamiento e, List<DatosAumento> opciones, int n, int total, Action<DatosAumento> fin)
        {
            if (EsMio(e.jugador))
            {
                DatosAumento elegido = null;
                yield return pantallaAumentos.Elegir(e.jugador, opciones, n, total, a => elegido = a);
                if (EnLinea) Enviar('A', opciones.IndexOf(elegido).ToString());
                fin(elegido);
                yield break;
            }
            MostrarAvisoFijo($"{Ajustes.NombreCorto(e.jugador)} elige su aumento…");
            string m = null;
            yield return EsperarRival('A', x => m = x);
            int k = int.TryParse(m, out int r) ? r : -1;
            fin(k >= 0 && k < opciones.Count ? opciones[k] : null);
            if (textoAviso != null) textoAviso.gameObject.SetActive(false);
        }

        /// <summary>En línea la mano del que no juega en este teléfono va boca abajo y sin botones.</summary>
        void TaparManoAjena()
        {
            bool tapar = EnLinea && !TurnoMio;
            var reverso = tapar ? manoCartas.DorsoActual : null;
            foreach (var v in manoCartas.CartasEnMano()) v.Tapar(tapar, reverso);
            foreach (var v in manoCartas.CartasEnZona()) v.Tapar(tapar, reverso);
            if (!tapar) return;
            if (botonJugar != null) botonJugar.interactable = false;
            if (botonSaltarTurno != null) botonSaltarTurno.interactable = false;
            manoCartas.Activa = false;
        }
    }
}
