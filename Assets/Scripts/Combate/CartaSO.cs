using UnityEngine;

namespace RiftDeck.Combate
{
    [CreateAssetMenu(menuName = "RiftDeck/Combate/Carta", fileName = "Carta")]
    public class CartaSO : ScriptableObject
    {
        public string id;
        public string nombreCarta;
        [Min(0)] public int costo = 1;
        public int valorBase;
        [Tooltip("Tipo principal: un físico (carta física) o un elemento (hechizo)")]
        public TipoDano tipoDano;
        [Tooltip("Elementos de más. En una carta física son su elemento (Espada ígnea = Cortante + Fuego); dentro de la carta se promedian (C12)")]
        public TipoDano[] elementosExtra = new TipoDano[0];
        public Velocidad velocidad = Velocidad.Lenta;
        public CategoriaCarta categoria = CategoriaCarta.Ataque;
        [Tooltip("Solo para las cartas de Sabotaje")]
        public TipoSabotaje sabotaje;
        [Tooltip("Solo para las cartas de Respuesta")]
        public TipoRespuesta respuesta;
        [Tooltip("Solo para las cartas de Utilidad")]
        public TipoUtilidad utilidad;
        [Tooltip("Cuántas cartas roba o quema (Utilidad) o cuántas cartas al azar toca (sabotajes de mano)")]
        [Min(0)] public int cantidad;
        [TextArea] public string descripcion;
        public Sprite spriteIlustracion;
        [Tooltip("Ícono del centro para las cartas que no hacen daño (robar, reserva, sabotaje…). Vacío = el del tipo de daño")]
        public Sprite iconoCentro;
        [Header("Especiales (aumentos, Fase 10b)")]
        [Tooltip("En cuántos golpes se reparte el daño (armas). El primero suma eslabón; el resto va como Ráfaga")]
        [Min(1)] public int disparos = 1;
        [Tooltip("Compuestos directos (ids del catálogo, p. ej. fuego__hielo = Explosivo): los aumentos se saltan la regla de combinar")]
        public string[] compuestos = new string[0];
        [Tooltip("arma, prohibido… (vacío = carta normal)")]
        public string especial = "";
        [Tooltip("Para jugarla hay que quemar antes esta cantidad de cartas de la mano, elegidas (Cataclismo)")]
        [Min(0)] public int quemarAlJugar;

        public bool TieneIlustracion => spriteIlustracion != null;
        public bool EsFisica => TiposDanoUtil.EsFisico(tipoDano);
        public bool EsAtaque => categoria == CategoriaCarta.Ataque;
    }
}
