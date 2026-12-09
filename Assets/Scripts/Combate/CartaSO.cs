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
        [TextArea] public string descripcion;
        public Sprite spriteIlustracion;

        public bool TieneIlustracion => spriteIlustracion != null;
        public bool EsFisica => TiposDanoUtil.EsFisico(tipoDano);
        public bool EsAtaque => categoria == CategoriaCarta.Ataque;
    }
}
