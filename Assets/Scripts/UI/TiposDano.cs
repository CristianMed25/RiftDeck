using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftDeck.UI
{
    /// <summary>
    /// Cómo se ve cada tipo de daño: color de la franja e ícono. Es una lista y no un
    /// enum porque los tipos todavía no están cerrados (los decide el integrante 1).
    /// Nunca se depende solo del color: siempre va ícono + color.
    /// </summary>
    [CreateAssetMenu(menuName = "RiftDeck/Tipos de daño", fileName = "TiposDano")]
    public class TiposDano : ScriptableObject
    {
        [Serializable]
        public class Tipo
        {
            public string id;
            public string nombre;
            public Color color = Color.white;
            public Sprite icono;
            [Tooltip("Elemento opuesto (Fuego ↔ Hielo, Luz ↔ Oscuridad); vacío si no tiene")]
            public string opuesto;
            public bool fisico;
            [Tooltip("Estado base que deja (§4.3–4.4)")]
            public string estado;
        }

        public List<Tipo> tipos = new List<Tipo>();

        public Color ColorDe(string id) { var t = Buscar(id); return t != null ? t.color : Color.white; }

        public Tipo Buscar(string id) => tipos.Find(t => string.Equals(t.id, id, StringComparison.OrdinalIgnoreCase));
    }
}
