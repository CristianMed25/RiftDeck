using System;
using System.Collections;
using System.Collections.Generic;
using RiftDeck.UI;
using UnityEngine;

namespace RiftDeck.Combate
{
    /// <summary>
    /// Mano persistente: lo que no se juega se guarda de un turno al otro (y de un piso al otro).
    /// Cada turno llegan cartas nuevas (al menos 3, o hasta tener 5); si la mano pasa de su máximo,
    /// se queman las más viejas. Quemar una carta la saca del mazo hasta el próximo piso.
    /// También: elegir cartas de la mano para quemarlas (Cataclismo, Reciclaje, Purga) y las
    /// cartas de Utilidad.
    /// </summary>
    public partial class ControladorCombate
    {
        public const int MaxMano = 12;
        const int ManoInicial = 5, RoboPorTurno = 2;

        readonly Transform[] guardadas = new Transform[2];

        /// <summary>Contenedor oculto con la mano guardada de cada jugador.</summary>
        Transform Guardadas(Enfrentamiento e)
        {
            int i = e.jugador - 1;
            if (guardadas[i] == null)
            {
                var go = new GameObject("ManoGuardadaJ" + e.jugador, typeof(RectTransform));
                go.transform.SetParent(manoCartas.transform, false);
                go.SetActive(false);
                guardadas[i] = go.transform;
            }
            return guardadas[i];
        }

        int CapacidadDe(Enfrentamiento e) => Mathf.Max(3, MaxMano - e.capacidadMenos);

        /// <summary>Al pasar o terminar: la mano (y lo que quedó en la zona) se guarda tal cual.</summary>
        void GuardarMano(Enfrentamiento e)
        {
            foreach (var c in manoCartas.CartasEnZona()) manoCartas.MoverAMano(c);
            foreach (var v in manoCartas.CartasEnMano()) v.Marcar(false);
            manoCartas.Guardar(manoCartas.CartasEnMano(), Guardadas(e));
        }

        /// <summary>Vuelve la mano guardada (en el mismo orden: la primera es la más vieja).</summary>
        void RecuperarMano(Enfrentamiento e)
        {
            var g = Guardadas(e);
            var lista = new List<CardView>();
            foreach (Transform t in g) if (t.TryGetComponent<CardView>(out var v)) lista.Add(v);
            // ya estaban en la mano: vuelven sin volar desde el mazo (solo las nuevas se reparten)
            foreach (var v in lista) manoCartas.AgregarSinReparto(v);
        }

        /// <summary>Roba n cartas del mazo (Póker las cambia) y quema lo que desborde.</summary>
        void Robar(Enfrentamiento e, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var c = e.Robar();
                if (c == null) break;
                manoCartas.Agregar(VistaRobada(e, c));
            }
            if (n > 0) Sonar("carta", 0.15f);
            mazoInicializador.MostrarMazo(e.mazo.Count + e.descarte.Count > 0);
            RevisarDesborde(e);
        }

        /// <summary>Si la mano pasa de su máximo, se queman las más viejas.</summary>
        void RevisarDesborde(Enfrentamiento e)
        {
            var mano = manoCartas.CartasEnMano();
            // las que acaban de entrar todavía no están en el layout: cuentan igual
            int sobran = mano.Count - CapacidadDe(e);
            if (sobran <= 0) return;
            // el Arsenal no se quema: se queman las más viejas de las demás
            var quemables = mano.FindAll(v => !EsArsenal(v));
            var quemar = quemables.GetRange(0, Mathf.Min(sobran, quemables.Count));
            if (quemar.Count == 0) return;
            QuemarCartas(e, quemar);
            MostrarAviso($"¡Mano llena! Se queman {sobran} carta{(sobran > 1 ? "s" : "")}");
        }

        /// <summary>Quema cartas de la mano: salen del mazo hasta el próximo piso.</summary>
        void QuemarCartas(Enfrentamiento e, List<CardView> cartas)
        {
            cartas.RemoveAll(EsArsenal);
            foreach (var v in cartas)
            {
                if (v == null) continue;
                marcadas.Remove(v);
                if (v.Datos.EsArcano) e.arcanos.Remove(v.Datos.arcano - 1);
                else if (v.Datos.Es(DatosCarta.Arsenal)) { }
                else if (v.Carta != null && !Generada(v) && !EsArma(v) && v.Carta.especial != "prohibido") e.agotadas.Add(v.Carta);
            }
            manoCartas.Quemar(cartas);
            Sonar("quemar");
        }

        // ---------------------------------------------------------------- elegir cartas

        List<CardView> seleccion;
        int seleccionNecesita;
        Action<List<CardView>> alTerminarSeleccion;
        string motivoSeleccion;

        bool Seleccionando => seleccion != null;

        /// <summary>El jugador toca n cartas de su mano (sin contar las excluidas); al llegar a n se llama fin.</summary>
        bool EmpezarSeleccion(int n, string motivo, ICollection<CardView> excluir, Action<List<CardView>> fin)
        {
            int disponibles = manoCartas.CartasEnMano().FindAll(v => !EsArsenal(v) && (excluir == null || !excluir.Contains(v))).Count;
            if (disponibles < n) { MostrarAviso($"Necesitas {n} carta{(n > 1 ? "s" : "")} en la mano para quemar"); return false; }
            seleccion = new List<CardView>();
            seleccionNecesita = n;
            alTerminarSeleccion = fin;
            motivoSeleccion = motivo;
            // en línea, si elige el rival, su lista llega por la red
            if (!EsMio(Activo)) { StartCoroutine(SeleccionDelRival()); return true; }
            AvisoSeleccion();
            return true;
        }

        void AvisoSeleccion() =>
            MostrarAvisoFijo($"{motivoSeleccion}: elige {seleccionNecesita - seleccion.Count} más (JUGAR cancela)");

        void CancelarSeleccion()
        {
            if (seleccion == null) return;
            if (EnLinea && TurnoMio) Enviar('S', "x");
            foreach (var v in seleccion) if (v != null) v.Marcar(false);
            seleccion = null;
            alTerminarSeleccion = null;
            MostrarAviso("Cancelado");
        }

        /// <summary>Toque durante la selección: marca o desmarca; al completar, termina.</summary>
        void TocarEnSeleccion(CardView v)
        {
            if (manoCartas.EnZona(v)) return;
            if (EsArsenal(v)) { MostrarAviso("El Arsenal no se puede quemar"); return; }
            if (seleccion.Contains(v)) { seleccion.Remove(v); v.Marcar(false); AvisoSeleccion(); return; }
            seleccion.Add(v);
            v.Marcar(true);
            if (seleccion.Count < seleccionNecesita) { AvisoSeleccion(); return; }
            var elegidas = seleccion;
            var fin = alTerminarSeleccion;
            seleccion = null;
            alTerminarSeleccion = null;
            if (EnLinea && TurnoMio) Enviar('S', Ids(elegidas));
            fin?.Invoke(elegidas);
        }

        // ---------------------------------------------------------------- cartas de utilidad

        IEnumerator JugarUtilidad(CardView vista)
        {
            var e = Actual;
            var c = vista.Carta;
            int costo = CostoDe(vista);
            if (costo > e.mana.Disponible - CostoZona()) { MostrarAviso("¡No te alcanza el maná!"); yield break; }

            if (c.utilidad == TipoUtilidad.Reciclar || c.utilidad == TipoUtilidad.Purgar)
            {
                int n = c.utilidad == TipoUtilidad.Reciclar ? 1 : Mathf.Min(Mathf.Max(1, c.cantidad), manoCartas.CartasEnMano().Count - 1);
                if (n <= 0) { MostrarAviso("No tienes cartas para quemar"); yield break; }
                bool listo = false;
                List<CardView> elegidas = null;
                if (!EmpezarSeleccion(n, c.nombreCarta, new[] { vista }, l => { elegidas = l; listo = true; })) yield break;
                while (!listo && Seleccionando) yield return null;
                if (!listo) yield break;
                ocupado = true;
                PagarUtilidad(e, vista);
                QuemarCartas(e, elegidas);
                yield return new WaitForSeconds(0.5f);
                if (c.utilidad == TipoUtilidad.Reciclar) Robar(e, 2);
                else
                {
                    e.mana.SumarReserva(elegidas.Count);
                    if (panelEnemigo != null) panelEnemigo.Texto($"+{elegidas.Count} RESERVA", PaletaUI.VioletaReserva);
                }
            }
            else if (c.utilidad == TipoUtilidad.Antimagia)
            {
                ocupado = true;
                PagarUtilidad(e, vista);
                yield return Antimagia(e);
            }
            else
            {
                ocupado = true;
                PagarUtilidad(e, vista);
                yield return new WaitForSeconds(0.2f);
                Robar(e, Mathf.Max(1, c.cantidad));
                Sonar("robar");
            }
            yield return new WaitForSeconds(0.3f);
            ocupado = false;
            Refrescar();
        }

        void PagarUtilidad(Enfrentamiento e, CardView vista)
        {
            int deReserva = e.mana.Pagar(CostoDe(vista));
            if (deReserva > 0) e.usoReservaEsteTurno = true;
            e.jugoEsteTurno = true;
            marcadas.Remove(vista);
            e.descarte.Add(vista.Carta);
            manoCartas.Descartar(vista);
            Sonar("carta");
        }

        /// <summary>Cataclismo y compañía: antes de jugar la zona hay que quemar cartas elegidas.</summary>
        int QuemarParaJugar(List<CardView> zona)
        {
            int n = 0;
            foreach (var v in zona) if (v != null && v.Carta != null) n += v.Carta.quemarAlJugar;
            return n;
        }

        // ---------------------------------------------------------------- aviso fijo

        void MostrarAvisoFijo(string texto)
        {
            if (textoAviso == null) return;
            if (avisoEnCurso != null) { StopCoroutine(avisoEnCurso); avisoEnCurso = null; }
            textoAviso.text = texto;
            textoAviso.color = PaletaUI.Oro;
            textoAviso.gameObject.SetActive(true);
        }

        static void Sonar(string id, float variacion = 0.08f) => SonidoRift.Efecto(id, variacion);
    }
}
