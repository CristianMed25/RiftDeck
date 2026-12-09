using System.Collections.Generic;
using UnityEngine;

namespace RiftDeck.UI
{
    /// <summary>
    /// Lo que muestra el Perfil, guardado en el teléfono (PlayerPrefs): partidas, victorias y
    /// récord de cada jugador, cuánto daño hizo de cada tipo y los últimos duelos.
    /// "Borrar progreso" en Configuración lo borra junto con el oro.
    /// </summary>
    public static class Estadisticas
    {
        public const int DuelosGuardados = 3;

        public struct Duelo
        {
            public int puntosJ1, puntosJ2;
            /// <summary>0 = empate.</summary>
            public int Ganador => puntosJ1 == puntosJ2 ? 0 : puntosJ1 > puntosJ2 ? 1 : 2;
        }

        public static int Partidas => PlayerPrefs.GetInt("est_partidas", 0);
        public static int Victorias(int jugador) => PlayerPrefs.GetInt("est_victorias_j" + jugador, 0);
        public static int Record(int jugador) => PlayerPrefs.GetInt("est_record_j" + jugador, 0);
        public static int Dano(int jugador, string tipo) => PlayerPrefs.GetInt($"est_dano_j{jugador}_{tipo}", 0);

        /// <summary>Lo llama el combate en cada jugada (se guarda en disco al terminar la partida).</summary>
        public static void SumarDano(int jugador, string tipo, int dano)
        {
            if (dano <= 0 || string.IsNullOrEmpty(tipo)) return;
            PlayerPrefs.SetInt($"est_dano_j{jugador}_{tipo}", Dano(jugador, tipo) + dano);
        }

        /// <summary>Partida Solo: solo cuenta la partida y el récord de J1 (no hay a quién ganarle).</summary>
        public static void RegistrarSolo(int total)
        {
            PlayerPrefs.SetInt("est_partidas", Partidas + 1);
            PlayerPrefs.SetInt("est_record_j1", Mathf.Max(Record(1), total));
            PlayerPrefs.Save();
        }

        /// <summary>Una vez por partida, desde la pantalla de resultados.</summary>
        public static void RegistrarPartida(int totalJ1, int totalJ2)
        {
            PlayerPrefs.SetInt("est_partidas", Partidas + 1);
            var duelo = new Duelo { puntosJ1 = totalJ1, puntosJ2 = totalJ2 };
            if (duelo.Ganador != 0) PlayerPrefs.SetInt("est_victorias_j" + duelo.Ganador, Victorias(duelo.Ganador) + 1);
            PlayerPrefs.SetInt("est_record_j1", Mathf.Max(Record(1), totalJ1));
            PlayerPrefs.SetInt("est_record_j2", Mathf.Max(Record(2), totalJ2));

            // el más nuevo primero
            for (int i = DuelosGuardados - 1; i > 0; i--)
                PlayerPrefs.SetString("est_duelo_" + i, PlayerPrefs.GetString("est_duelo_" + (i - 1), ""));
            PlayerPrefs.SetString("est_duelo_0", totalJ1 + "|" + totalJ2);
            PlayerPrefs.Save();
        }

        public static List<Duelo> UltimosDuelos()
        {
            var lista = new List<Duelo>();
            for (int i = 0; i < DuelosGuardados; i++)
            {
                var partes = PlayerPrefs.GetString("est_duelo_" + i, "").Split('|');
                if (partes.Length == 2 && int.TryParse(partes[0], out int a) && int.TryParse(partes[1], out int b))
                    lista.Add(new Duelo { puntosJ1 = a, puntosJ2 = b });
            }
            return lista;
        }
    }

    public enum TipoModo { Rapida, Escala }

    /// <summary>
    /// Lo que se elige antes del combate (pantallas Modo y Lobby): el modo (Partida rápida o
    /// Escala) y la semilla compartida. Los enemigos de cada piso salen de SecuenciaEnemigos con
    /// el flujo "enemigos" de la semilla, así que el Lobby y el Combate eligen el mismo.
    /// </summary>
    public enum ModoJugadores { Solo, Local, EnLinea }

    public static class ModoPartida
    {
        /// <summary>Pisos de cada modo: Rápida 1, Escala 4 (Normal → Medio → Élite → Jefe).</summary>
        public const int PisosEscala = 4;
        public const int PisosRapida = 1;
        // nombres viejos, para la pantalla Modo
        public const int RondasDuelo = PisosEscala;
        public const int RondasRapida = PisosRapida;

        public static TipoModo Tipo { get; set; } = TipoModo.Escala;

        /// <summary>Quién juega: solo contra los bichos, 2 en el mismo teléfono o en línea (rama de otro integrante).</summary>
        public static ModoJugadores Jugadores { get; set; } = ModoJugadores.Local;
        public static bool Solo => Jugadores == ModoJugadores.Solo;
        /// <summary>Pisos de la partida (= rondas del GestorPartida).</summary>
        public static int Rondas
        {
            get => Tipo == TipoModo.Rapida ? PisosRapida : PisosEscala;
            set => Tipo = value <= PisosRapida ? TipoModo.Rapida : TipoModo.Escala;
        }
        public static bool Rapida => Tipo == TipoModo.Rapida;
        /// <summary>0 = sin semilla (al azar).</summary>
        public static int Semilla { get; set; }

        public static string Codigo(int semilla) => $"#{(semilla >> 12) & 0xFFF:X3}-{semilla & 0xFFF:X3}";

        /// <summary>Flujo separado de la semilla maestra (§3.1): "enemigos", "ofertas", "mazo", "azar1"…</summary>
        public static int Flujo(string nombre)
        {
            unchecked
            {
                int h = Semilla == 0 ? 17 : Semilla;
                foreach (char c in nombre) h = h * 31 + c;
                return h;
            }
        }
    }
}
