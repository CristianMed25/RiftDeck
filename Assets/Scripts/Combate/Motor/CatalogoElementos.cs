using System;
using System.Collections.Generic;

namespace RiftDeck.Combate.Motor
{
    /// <summary>
    /// Elementos, físicos y compuestos que entiende el motor (§4.3–4.5 de PLAN_COMBATE).
    /// Los ids van en minúscula y sin tilde: "fuego", "cortante", "fuego__hielo".
    /// La clave de un compuesto es la de sus dos componentes ordenados alfabéticamente.
    /// </summary>
    public sealed class CatalogoElementos
    {
        public sealed class Elemento
        {
            public string id, nombre, opuesto;
        }

        public sealed class Compuesto
        {
            public string a, b, nombre, efecto;
            /// <summary>Ignora resistencia, inmunidad y absorción (Eclipse).</summary>
            public bool ignora;
            /// <summary>"" no quita nada, "todas" (Magnético) o "una" (Radiante).</summary>
            public string quita = "";
            /// <summary>Multiplicador extra de daño (Magma ×1.3, Fulgurita ×1.5).</summary>
            public double extra = 1;
            public string Id => Clave(a, b);
        }

        public readonly Dictionary<string, Elemento> elementos = new Dictionary<string, Elemento>();
        public readonly Dictionary<string, string> fisicos = new Dictionary<string, string>();
        public readonly Dictionary<string, Compuesto> compuestos = new Dictionary<string, Compuesto>();

        public static string Clave(string a, string b) =>
            string.CompareOrdinal(a, b) <= 0 ? a + "__" + b : b + "__" + a;

        public bool EsCompuesto(string id) => id != null && compuestos.ContainsKey(id);
        public bool EsFisico(string id) => id != null && fisicos.ContainsKey(id);

        public Compuesto CompuestoDe(string a, string b) =>
            a != null && b != null && compuestos.TryGetValue(Clave(a, b), out var c) ? c : null;

        public string Nombre(string id)
        {
            if (string.IsNullOrEmpty(id)) return "—";
            if (elementos.TryGetValue(id, out var e)) return e.nombre;
            if (fisicos.TryGetValue(id, out var f)) return f;
            if (compuestos.TryGetValue(id, out var c)) return c.nombre;
            return id;
        }

        public void AgregarElemento(string id, string nombre, string opuesto) =>
            elementos[id] = new Elemento { id = id, nombre = nombre, opuesto = opuesto };

        public void AgregarCompuesto(string a, string b, string nombre, string efecto,
            bool ignora = false, string quita = "", double extra = 1)
        {
            var c = new Compuesto { a = a, b = b, nombre = nombre, efecto = efecto, ignora = ignora, quita = quita ?? "", extra = extra };
            compuestos[c.Id] = c;
        }

        // ids
        public const string Cortante = "cortante", Perforante = "perforante", Impacto = "impacto";
        public const string Fuego = "fuego", Hielo = "hielo", Rayo = "rayo", Toxina = "toxina", Luz = "luz", Oscuridad = "oscuridad";

        public static readonly string Explosivo = Clave(Fuego, Hielo);
        public static readonly string Radiactivo = Clave(Fuego, Rayo);
        public static readonly string Gas = Clave(Fuego, Toxina);
        public static readonly string Magnetico = Clave(Hielo, Rayo);
        public static readonly string Viral = Clave(Hielo, Toxina);
        public static readonly string Corrosivo = Clave(Rayo, Toxina);
        public static readonly string Radiante = Clave(Fuego, Luz);
        public static readonly string Destello = Clave(Rayo, Luz);
        public static readonly string Eclipse = Clave(Luz, Oscuridad);

        /// <summary>
        /// Lo que entra en la entrega: 3 físicos, los 6 elementos del núcleo (C9) y los 9 compuestos
        /// activos. Una pareja sin compuesto activo no reacciona.
        /// </summary>
        public static CatalogoElementos Nucleo()
        {
            var c = new CatalogoElementos();
            c.fisicos[Cortante] = "Cortante";
            c.fisicos[Perforante] = "Perforante";
            c.fisicos[Impacto] = "Impacto";
            c.AgregarElemento(Fuego, "Fuego", Hielo);
            c.AgregarElemento(Hielo, "Hielo", Fuego);
            c.AgregarElemento(Rayo, "Rayo", "agua");
            c.AgregarElemento(Toxina, "Toxina", null);
            c.AgregarElemento(Luz, "Luz", Oscuridad);
            c.AgregarElemento(Oscuridad, "Oscuridad", Luz);

            c.AgregarCompuesto(Fuego, Hielo, "Explosivo", "Carga explosiva: a la 3.ª carga detona y hace un 20 % de la vida máxima.");
            c.AgregarCompuesto(Fuego, Rayo, "Radiactivo", "Confusión (50 %): su próximo ataque puede fallar.");
            c.AgregarCompuesto(Fuego, Toxina, "Gas", "Nube: Veneno durante 3 turnos.");
            c.AgregarCompuesto(Hielo, Rayo, "Magnético", "Desmagnetizar (antes del golpe): rompe Escudo, Barrera y Defensa mayor.", quita: "todas");
            c.AgregarCompuesto(Hielo, Toxina, "Viral", "Viral: +50 % de daño recibido por carga (hasta 2), 3 turnos.");
            c.AgregarCompuesto(Rayo, Toxina, "Corrosivo", "Corrosión: −25 % de defensa física por carga (hasta 3).");
            c.AgregarCompuesto(Fuego, Luz, "Radiante", "Purificar (antes del golpe): le quita una defensa.", quita: "una");
            c.AgregarCompuesto(Rayo, Luz, "Destello", "Ceguera segura: su próximo ataque tiene 50 % de fallar.");
            c.AgregarCompuesto(Luz, Oscuridad, "Eclipse", "Ignora resistencia, inmunidad y absorción (R = 1).", ignora: true);
            return c;
        }
    }
}
