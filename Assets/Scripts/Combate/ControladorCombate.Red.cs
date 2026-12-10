using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using RiftDeck.Red;
using RiftDeck.UI;

namespace RiftDeck.Combate
{
    /// <summary>
    /// Combate en línea SIMULTÁNEO: cada jugador juega su propia escalada en su teléfono, a su ritmo
    /// (sus turnos, su bicho, su mano). Del rival solo se ve su marcador y lo que le hace a uno con
    /// sabotajes. El primero que llega al final gana y el otro pierde en ese momento.
    ///
    /// Mensajes ("tipo|datos"):
    ///  E|piso~total~porPiso~bicho~mano~sabotajes   estado propio, para el HUD del rival
    ///                                              (sabotajes = los que el rival me dejó y siguen boca abajo)
    ///  B|carta~elemento                            sabotaje para el rival (colocado, reflejado o de arcano)
    ///  F|total                                     llegué al final: el rival pierde
    /// </summary>
    public partial class ControladorCombate
    {
        IServicioRed red;
        readonly Queue<string> recibidas = new Queue<string>();
        bool rivalSeFue;
        /// <summary>Ya hay ganador (por llegada): no se procesa nada más.</summary>
        bool dueloCerrado;
        string ultimoEstado;

        // lo que se sabe del rival (llega por E)
        int rivalPiso, rivalTotal, rivalMano, rivalBocaAbajo;
        int[] rivalPorPiso = new int[1];
        string rivalBicho = "empezando…";

        bool EnLinea => ModoPartida.Jugadores == ModoJugadores.EnLinea && SesionOnline.Activa;
        int Yo => SesionOnline.MiIndice;
        int ElRival => 3 - Yo;

        void IniciarRed()
        {
            if (!EnLinea) return;
            rivalPorPiso = new int[Mathf.Max(1, ModoPartida.Rondas)];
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
            // el ganador deja la sala abierta hasta salir de Resultados (así al rival le llega el F)
            if (partida == null || !partida.PartidaTerminada) red.Cancelar();
            red = null;
        }

        void AlRecibir(byte[] datos)
        {
            if (datos != null) recibidas.Enqueue(Encoding.UTF8.GetString(datos));
        }

        void AlIrseRival() => Abandono("Tu rival salió de la partida");
        void AlDesconectarse(string motivo) => Abandono("Se perdió la conexión");

        void Abandono(string texto)
        {
            if (rivalSeFue || dueloCerrado || partida == null || partida.PartidaTerminada) return;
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

        void Enviar(char tipo, string datos)
        {
            if (red == null || !EnLinea || dueloCerrado) return;
            red.EnviarAccion(Encoding.UTF8.GetBytes(tipo + "|" + datos));
        }

        // ---------------------------------------------------------------- recibir

        void Update()
        {
            if (!EnLinea || rivalSeFue || dueloCerrado) return;
            while (recibidas.Count > 0)
            {
                string m = recibidas.Peek();
                char tipo = m.Length > 0 ? m[0] : ' ';
                string d = m.Length > 2 ? m.Substring(2) : "";
                if (tipo == 'E') { recibidas.Dequeue(); LeerEstadoRival(d); continue; }
                if (tipo == 'F')
                {
                    recibidas.Dequeue();
                    if (int.TryParse(d, out int total)) rivalTotal = total;
                    StopAllCoroutines();
                    StartCoroutine(PerderPorLlegada());
                    return;
                }
                // un sabotaje se agrega entre jugadas, no mientras se resuelve otra cosa
                if (ocupado || Seleccionando || partida == null || partida.PartidaTerminada) return;
                recibidas.Dequeue();
                if (tipo == 'B') RecibirSabotaje(d);
            }
        }

        void LeerEstadoRival(string d)
        {
            var p = d.Split('~');
            if (p.Length < 6) return;
            int.TryParse(p[0], out rivalPiso);
            int.TryParse(p[1], out rivalTotal);
            var porPiso = p[2].Split(',');
            for (int i = 0; i < rivalPorPiso.Length && i < porPiso.Length; i++) int.TryParse(porPiso[i], out rivalPorPiso[i]);
            rivalBicho = p[3];
            int.TryParse(p[4], out rivalMano);
            // los sabotajes míos que el rival tiene boca abajo (para Previsión y el máximo por lado)
            var lado = peleas[ElRival - 1];
            if (lado == null) return;
            lado.sabotajes.Clear();
            if (p[5].Length > 0)
                foreach (var x in p[5].Split(','))
                {
                    var partes = x.Split(':');
                    var carta = BuscarSabotaje(partes[0]);
                    if (carta == null) continue;
                    lado.sabotajes.Add(new SabotajeColocado { carta = carta, puestoPor = Yo, elemento = partes.Length > 1 && partes[1] != "" ? partes[1] : null });
                }
            rivalBocaAbajo = lado.sabotajes.Count;
            if (!ocupado) Refrescar();
        }

        CartaSO BuscarSabotaje(string nombre)
        {
            if (cartasSabotaje != null) foreach (var c in cartasSabotaje) if (c != null && c.nombreCarta == nombre) return c;
            return null;
        }

        /// <summary>Un sabotaje del rival: queda boca abajo en mi lado (la Carga se esconde en una carta mía).</summary>
        void RecibirSabotaje(string d)
        {
            var p = d.Split('~');
            var carta = BuscarSabotaje(p[0]);
            if (carta == null) return;
            string elemento = p.Length > 1 && p[1] != "" ? p[1] : null;
            var e = Actual;
            if (carta.sabotaje == TipoSabotaje.CargaSecreta)
            {
                if (e.sellado) { e.sellado = false; MostrarAviso($"Tu Antimagia anuló una carga de {Ajustes.NombreCorto(ElRival)}"); }
                else
                {
                    var cartas = new List<CardView>();
                    foreach (var v in manoCartas.CartasEnMano())
                        if (v.Carta != null && v.Carta.EsAtaque && string.IsNullOrEmpty(v.cargaSecreta)) cartas.Add(v);
                    foreach (Transform t in Guardadas(e))
                        if (t.TryGetComponent<CardView>(out var v) && v.Carta != null && v.Carta.EsAtaque && string.IsNullOrEmpty(v.cargaSecreta)) cartas.Add(v);
                    if (cartas.Count > 0)
                    {
                        string[] tipos = { "cura", "barrera", "limpia" };
                        cartas[e.azar.Next(cartas.Count)].cargaSecreta = tipos[e.azar.Next(tipos.Length)];
                    }
                    MostrarAviso($"{Ajustes.NombreCorto(ElRival)} escondió algo en tus cartas…");
                }
            }
            else
            {
                e.sabotajes.Add(new SabotajeColocado { carta = carta, puestoPor = ElRival, elemento = elemento });
                MostrarAviso($"{Ajustes.NombreCorto(ElRival)} te dejó un sabotaje boca abajo");
            }
            Sonar("sabotaje");
            Refrescar();
        }

        // ---------------------------------------------------------------- enviar

        void MandarSabotaje(CartaSO carta, string elemento)
        {
            Enviar('B', carta.nombreCarta + "~" + (elemento ?? ""));
            // copia local hasta que llegue el estado del rival (cuenta para el máximo boca abajo)
            if (carta.sabotaje != TipoSabotaje.CargaSecreta)
                peleas[ElRival - 1].sabotajes.Add(new SabotajeColocado { carta = carta, puestoPor = Yo, elemento = elemento });
        }

        /// <summary>Manda mi estado si cambió (se llama en cada Refrescar).</summary>
        void EnviarEstado()
        {
            if (!EnLinea || red == null || dueloCerrado || peleas[Yo - 1] == null) return;
            var e = peleas[Yo - 1];
            var sabs = new List<string>();
            foreach (var s in e.sabotajes) if (s.puestoPor == ElRival) sabs.Add(s.carta.nombreCarta + ":" + (s.elemento ?? ""));
            string bicho = e.enemigo == null ? "" : e.muerto ? "bicho muerto" : $"bicho {Mathf.Max(0, e.vidaEnemigo)}/{e.enemigo.vida}";
            int enMano = manoCartas.CartasEnMano().Count + manoCartas.CartasEnZona().Count;
            string estado = $"{piso}~{partida.ObtenerPuntosTotales(Yo)}~{string.Join(",", partida.ObtenerPuntosPorRonda(Yo))}~{bicho}~{enMano}~{string.Join(",", sabs)}";
            if (estado == ultimoEstado) return;
            ultimoEstado = estado;
            Enviar('E', estado);
        }

        string TextoRival()
        {
            string t = $"piso {rivalPiso + 1}/{secuencia.Pisos} · {rivalBicho} · mano {rivalMano}";
            if (rivalBocaAbajo > 0) t += $" · {rivalBocaAbajo} tuyos boca abajo";
            return t;
        }

        // ---------------------------------------------------------------- final

        /// <summary>Llegué al final primero: gano y el rival pierde en ese momento.</summary>
        IEnumerator GanarPorLlegada()
        {
            EnviarEstado();
            Enviar('F', partida.ObtenerPuntosTotales(Yo).ToString());
            dueloCerrado = true;
            ocupado = true;
            manoCartas.Activa = false;
            Sonar("turno");
            yield return Aviso($"Llegaste al final antes que {Ajustes.NombreCorto(ElRival)}", "¡GANASTE!", PaletaUI.DeJugador(Yo), null);
            IrAResultados(Yo);
        }

        IEnumerator PerderPorLlegada()
        {
            dueloCerrado = true;
            ocupado = true;
            manoCartas.Activa = false;
            yield return Aviso($"{Ajustes.NombreCorto(ElRival)} llegó al final primero", "¡PERDISTE!", PaletaUI.Rosa, null);
            IrAResultados(ElRival);
        }

        void IrAResultados(int ganador)
        {
            var mios = partida.ObtenerPuntosPorRonda(Yo);
            var suyos = (int[])rivalPorPiso.Clone();
            ResultadoPartida.Guardar(Yo == 1 ? mios : suyos, Yo == 1 ? suyos : mios);
            ResultadoPartida.Ganador = ganador;
            SceneManager.LoadScene("Resultados");
        }
    }
}
