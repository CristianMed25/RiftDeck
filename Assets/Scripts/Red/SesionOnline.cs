namespace RiftDeck.Red
{
    /// <summary>
    /// Estado de la partida online que viaja entre escenas (análogo a
    /// <see cref="RiftDeck.UI.ModoPartida"/>, pero para el modo en red). Lo rellena
    /// <see cref="ServicioRedFirebase"/> al emparejar y lo leen el Lobby y el combate.
    /// </summary>
    public static class SesionOnline
    {
        /// <summary>Hay una partida online en curso (si es falso, el flujo es local hot-seat).</summary>
        public static bool Activa { get; set; }
        /// <summary>Este teléfono es la autoridad (MasterClient = jugador 1).</summary>
        public static bool EsAutoridad { get; set; }
        /// <summary>Qué jugador soy: 1 = autoridad, 2 = invitado.</summary>
        public static int MiIndice { get; set; } = 1;
        /// <summary>Semilla compartida (determina enemigo y cartas en ambos clientes).</summary>
        public static int Semilla { get; set; }
        public static int Rondas { get; set; }
        public static string NombreJ1 { get; set; } = "J1";
        public static string NombreJ2 { get; set; } = "J2";

        public static void Reset()
        {
            Activa = false;
            EsAutoridad = false;
            MiIndice = 1;
            Semilla = 0;
            Rondas = 0;
            NombreJ1 = "J1";
            NombreJ2 = "J2";
        }
    }
}
