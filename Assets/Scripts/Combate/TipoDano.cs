namespace RiftDeck.Combate
{
    /// <summary>
    /// 3 físicos + los 6 elementos del núcleo (C9). El orden importa: está serializado como
    /// número en los assets (el antiguo "Elemental" = 3 pasa a ser Fuego).
    /// Color, ícono, opuesto y estado de cada uno están en el catálogo TiposDano (Datos/TiposDano).
    /// </summary>
    public enum TipoDano
    {
        Cortante,
        Perforante,
        Impacto,
        Fuego,
        Hielo,
        Rayo,
        Toxina,
        Luz,
        Oscuridad
    }

    /// <summary>Velocidad de Runeterra (§6.1).</summary>
    public enum Velocidad
    {
        /// <summary>Solo en la zona, en tu fase principal. Las cartas fuertes.</summary>
        Lenta,
        /// <summary>En tu turno o como respuesta a un sabotaje. Defensivas y contraataques.</summary>
        Rapida,
        /// <summary>Se resuelve al tocarla; no suma eslabón ni rompe la cadena. Utilidad.</summary>
        Rafaga
    }

    public enum CategoriaCarta { Ataque, Sabotaje, Respuesta, Utilidad }

    /// <summary>Cartas de utilidad: robar, reciclar (quema 1 y roba 2), purgar (quema y gana reserva) o antimagia (sabotajes).</summary>
    public enum TipoUtilidad { Ninguna, Robar, Reciclar, Purgar, Antimagia }

    public enum TipoSabotaje { Ninguno, CeboElemental, Niebla, Rompecadenas, Impuesto, EscudoPrestado, Panico, Saqueo, ManoCorta, Inflacion, CargaSecreta, Avalancha }

    public enum TipoRespuesta { Ninguna, Disipar, Reflejo, Prevision }

    public static class TiposDanoUtil
    {
        public static bool EsFisico(TipoDano t) => t <= TipoDano.Impacto;
        public static string Id(TipoDano t) => t.ToString().ToLowerInvariant();
    }
}
