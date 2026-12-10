using System;

namespace RiftDeck.Red
{
    /// <summary>
    /// Costura de red del juego: emparejamiento (buscar partida), estado de la sesión
    /// y canal de mensajes. Deliberadamente NO conoce combate ni Unity concreto, para que
    /// la futura reescritura del combate se enchufe aquí sin tocar el transporte (hoy Firebase).
    /// La implementación viva es <see cref="ServicioRedFirebase"/>.
    /// </summary>
    public interface IServicioRed
    {
        /// <summary>Mensaje legible de estado para la UI ("Conectando…", "Buscando rival…", …).</summary>
        event Action<string> OnEstado;
        /// <summary>Sala completa (2 jugadores) y <see cref="SesionOnline"/> ya rellenada.</summary>
        event Action OnEmparejado;
        /// <summary>El rival dejó la sala estando ya emparejados.</summary>
        event Action OnJugadorSale;
        /// <summary>Se perdió la conexión; el argumento es el motivo.</summary>
        event Action<string> OnDesconectado;
        /// <summary>Acción recibida del rival (sin uso en esta fase; listo para el combate en red).</summary>
        event Action<byte[]> OnAccionRecibida;

        bool Conectado { get; }
        /// <summary>Verdadero en el jugador que manda (MasterClient = jugador 1).</summary>
        bool EsAutoridad { get; }
        int JugadoresEnSala { get; }
        /// <summary>Reloj sincronizado entre ambos clientes (para arranques a la vez).</summary>
        double TiempoRed { get; }
        /// <summary>Instante de red fijado por la autoridad para arrancar; 0 si aún no se fijó.</summary>
        double TiempoInicioPartida { get; }

        void BuscarPartida(string nombreJugador);
        void Cancelar();
        /// <summary>Solo la autoridad: publica el instante (en <see cref="TiempoRed"/>) de arranque.</summary>
        void FijarInicioPartida(double tiempoRed);
        /// <summary>Envía una acción al rival. Sin uso en esta fase; reservado para el combate en red.</summary>
        void EnviarAccion(byte[] datos);
    }
}
