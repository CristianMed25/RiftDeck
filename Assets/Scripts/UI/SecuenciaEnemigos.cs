using System;
using UnityEngine;

namespace RiftDeck.UI
{
    /// <summary>
    /// Pisos de un modo (§1.3). En cada piso sale uno de sus enemigos al azar, con el flujo
    /// "enemigos" de la semilla: el mismo para los dos jugadores y para el Lobby.
    /// </summary>
    [CreateAssetMenu(menuName = "RiftDeck/Secuencia de enemigos", fileName = "Secuencia")]
    public class SecuenciaEnemigos : ScriptableObject
    {
        [Serializable]
        public class Piso
        {
            public string nombre;
            public DatosEnemigo[] opciones;
        }

        public TipoModo modo;
        public Piso[] pisos;

        public int Pisos => pisos != null ? pisos.Length : 0;

        /// <summary>El enemigo del piso (0 = primero) para la semilla de la partida.</summary>
        public DatosEnemigo Enemigo(int piso)
        {
            var p = pisos[Mathf.Clamp(piso, 0, pisos.Length - 1)];
            var rng = new System.Random(ModoPartida.Flujo("enemigos"));
            int k = 0;
            // se avanza el flujo piso a piso para que cada piso tenga su tirada
            for (int i = 0; i <= piso; i++) k = rng.Next(1 << 20);
            return p.opciones[k % p.opciones.Length];
        }
    }
}
