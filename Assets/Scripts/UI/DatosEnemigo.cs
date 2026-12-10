using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftDeck.UI
{
    public enum NivelEnemigo { Normal, Medio, Elite, Jefe }

    /// <summary>
    /// Un enemigo: nombre, nivel, vida, resistencias en porcentaje (FFBE, §4.8), absorciones,
    /// habilidad y sus animaciones. Las resistencias valen para los 3 físicos y los 6 elementos;
    /// un tipo que no aparece vale 0 % (normal).
    /// </summary>
    [CreateAssetMenu(menuName = "RiftDeck/Enemigo", fileName = "Enemigo")]
    public class DatosEnemigo : ScriptableObject
    {
        [Serializable]
        public class Resistencia
        {
            public string tipo;
            [Tooltip("Obsoleto: se usa porcentaje")]
            [HideInInspector] public float multiplicador = 1f;
            [Tooltip("+50 resiste (x0.5), 0 normal, −50 débil (x1.5), 100 o más inmune")]
            public float porcentaje;
        }

        public string nombre;
        public NivelEnemigo nivel;
        public int vida = 100;
        [Tooltip("Escala entera en pantalla (los cuadros ya vienen recortados)")]
        public int escala = 2;
        [Tooltip("Daño de su ataque contra la vida del jugador")]
        public int ataque = 4;
        [Tooltip("Turnos que tiene cada jugador para matarlo")]
        public int limiteTurnos = 8;
        [Tooltip("Espíritu (SPR) en %: reduce el daño de los hechizos")]
        public float espiritu;
        [Tooltip("Elementos que lo curan (FFBE: basta con uno en el golpe)")]
        public List<string> absorbe = new List<string>();
        [Tooltip("Vacío o \"bloqueo\": el enemigo puede anular el daño del turno siguiente")]
        public string habilidad;
        [Tooltip("La primera vez que su vida llega a 0 se cura y gana un buff; la segunda muere")]
        public bool levantarse;
        [Range(0.1f, 1f)] public float curaAlLevantarse = 0.5f;
        [Tooltip("Buff que gana al levantarse (dura hasta el final del combate)")]
        public DatosEstado estadoAlLevantarse;
        [Tooltip("Debuff que lanza a todas las cartas de la mano (Penitencia del Caballero)")]
        public DatosEstado estadoCartas;
        [Tooltip("Lo lanza una sola vez: la primera vez que su vida baja a esta parte (0.5 = la mitad)")]
        [Range(0.05f, 1f)] public float umbralEstadoCartas = 0.5f;
        public List<Resistencia> resistencias = new List<Resistencia>();
        [Tooltip("El primero es el de reposo. Nombres: idle, ataque, golpe, muerte, bloqueo")]
        public AnimacionSprites.Clip[] clips;

        public bool EsJefe => nivel == NivelEnemigo.Jefe;

        public float Porcentaje(string tipo)
        {
            var r = resistencias != null ? resistencias.Find(x => x != null && string.Equals(x.tipo, tipo, StringComparison.OrdinalIgnoreCase)) : null;
            return r != null ? r.porcentaje : 0f;
        }

        public bool Absorbe(string tipo) =>
            absorbe != null && absorbe.Exists(a => string.Equals(a, tipo, StringComparison.OrdinalIgnoreCase));

        /// <summary>Multiplicador de daño de un tipo suelto: 1 − resistencia (0 si es inmune).</summary>
        public float Multiplicador(string tipo)
        {
            float p = Porcentaje(tipo);
            return p >= 100f ? 0f : 1f - Mathf.Max(-150f, p) / 100f;
        }

        public bool TieneSpritePrincipal =>
            clips != null && clips.Length > 0 &&
            clips[0] != null && clips[0].cuadros != null &&
            clips[0].cuadros.Length > 0 && clips[0].cuadros[0] != null;
    }
}
