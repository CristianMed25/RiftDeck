using System.Collections.Generic;
using RiftDeck.Combate.Motor;
using RiftDeck.UI;

namespace RiftDeck.Combate
{
    /// <summary>
    /// La pelea de un jugador contra SU copia del bicho del piso (§1.1, carrera local): misma
    /// semilla, misma vida y mismas resistencias que la del rival, pero cada uno con la suya.
    /// Guarda la vida y los estados del bicho, la cadena, el turno, el maná, el mazo y la vida
    /// del jugador. No conoce la escena.
    /// </summary>
    public sealed class Enfrentamiento
    {

        public readonly int jugador;
        public DatosEnemigo enemigo;
        public int vidaEnemigo;
        public readonly List<EstadoActivo> estados = new List<EstadoActivo>();
        public readonly EstadoCadena cadena = new EstadoCadena();
        public readonly ModeloMana mana = new ModeloMana();
        public int turno;

        public readonly List<CartaSO> mazo = new List<CartaSO>();
        public readonly List<CartaSO> descarte = new List<CartaSO>();
        /// <summary>Penitencia: cartas marcadas que vuelven a la mano cada turno hasta jugarlas.</summary>
        public readonly List<CartaSO> retenidas = new List<CartaSO>();

        public bool muerto, sinTurnos;
        public bool Terminado => muerto || sinTurnos;
        public bool seLevanto, penitenciaLanzada;
        public int puntosPiso;
        public bool jugoEsteTurno, bonoCadenaDado;
        /// <summary>Elementos que absorbe solo este turno (sabotaje Cebo elemental).</summary>
        public readonly List<string> absorbeTemporal = new List<string>();
        public bool ocultoPorNiebla;

        // Aumentos (Fase 9 y 10b)
        public readonly List<DatosAumento> aumentos = new List<DatosAumento>();
        public int todoONada;
        public float probProhibido = 0.125f;
        /// <summary>Racha de golpes seguidos del mismo tipo: cada golpe suma probabilidad de su estado.</summary>
        /// <summary>Quemadas este piso: vuelven al mazo en el próximo.</summary>
        public readonly List<CartaSO> agotadas = new List<CartaSO>();
        /// <summary>Sabotajes: cartas de más en el próximo robo (Avalancha) y mano máxima de menos (Mano corta).</summary>
        public int robarExtra, capacidadMenos;
        /// <summary>Ya se preparó el turno (maná, intención y mano) con la pantalla tapada.</summary>
        public bool turnoPreparado;
        /// <summary>Antimagia: el próximo sabotaje que se active contra este jugador se anula.</summary>
        public bool sellado;
        /// <summary>Caballero: turnos seguidos con escudo y turnos que le faltan para poder volver a bloquear.</summary>
        public int bloqueosSeguidos, enfriamientoBloqueo;
        /// <summary>Hechizos prohibidos: el turno anterior no salió ninguno (este sale seguro).</summary>
        public bool prohibidoFallo;
        /// <summary>Tríos de arcanos de sabotaje: los sabotajes cuestan esto menos de reserva.</summary>
        public int descuentoSabotaje;
        public string rachaTipo;
        public int rachaCuenta;
        /// <summary>Imbuir: el físico que absorbió una marca y su elemento, por cuántos pases más dura.</summary>
        public string imbuirFisico, imbuirElemento;
        public int imbuirTurnos;
        public int imbuyoEnTurno = -1;

        public bool Aumento(string id) => aumentos.Exists(a => a != null && a.id == id);
        /// <summary>Arcanos guardados en la mano (índices de Arcanos.asset); vuelven cada turno.</summary>
        public readonly List<int> arcanos = new List<int>();
        public int trios, manaArcano;
        /// <summary>Bono permanente de los tríos por familia (cortante, perforante, impacto, elemental), en %.</summary>
        public readonly Dictionary<string, double> bonoArcano = new Dictionary<string, double>();
        /// <summary>Armas jugadas (1 a 6, en el orden de CartasEspeciales.Armas).</summary>
        public readonly List<int> arsenal = new List<int>();

        // Intención (Fase 8): lo que hará el bicho al pasar el turno; se anuncia al empezarlo
        public Intencion intencion;
        public int intencionValor;
        public int danoEsteTurno;
        /// <summary>La cuenta paso a paso de la última jugada (para depurar y la vista previa).</summary>
        public string ultimoTexto;

        /// <summary>Sabotajes boca abajo en su lado (los puso el rival); solo se ve cuántos.</summary>
        public readonly List<SabotajeColocado> sabotajes = new List<SabotajeColocado>();
        public bool colocoEsteTurno;
        public bool usoReservaEsteTurno;
        public bool cebosDisparados;

        public readonly System.Random azar;
        public readonly System.Random barajador;

        public Enfrentamiento(int jugador, int semillaAzar, int semillaMazo)
        {
            this.jugador = jugador;
            azar = new System.Random(semillaAzar);
            barajador = new System.Random(semillaMazo);
        }

        public EstadoActivo Estado(string id) => estados.Find(e => e.datos != null && e.datos.id == id);
        public bool Tiene(string id) => Estado(id) != null;
        public int Cargas(string id) { var e = Estado(id); return e != null ? e.cargas : 0; }

        public void Barajar(List<CartaSO> lista)
        {
            for (int i = lista.Count - 1; i > 0; i--)
            {
                int k = barajador.Next(i + 1);
                (lista[i], lista[k]) = (lista[k], lista[i]);
            }
        }

        /// <summary>Roba una carta; si el mazo se vacía, baraja el descarte.</summary>
        public CartaSO Robar()
        {
            if (mazo.Count == 0 && descarte.Count > 0)
            {
                mazo.AddRange(descarte);
                descarte.Clear();
                Barajar(mazo);
            }
            if (mazo.Count == 0) return null;
            var c = mazo[0];
            mazo.RemoveAt(0);
            return c;
        }

        /// <summary>El bicho tal como lo ve el motor, armado con sus datos y sus estados.</summary>
        public BichoDano Bicho()
        {
            var b = new BichoDano
            {
                nombre = enemigo.nombre,
                vidaMax = enemigo.vida,
                vida = vidaEnemigo,
                jefe = enemigo.EsJefe,
                espiritu = enemigo.espiritu,
                escudo = Tiene("escudo"),
                barrera = Cargas("barrera"),
                defensaMayor = Tiene("defensaMayor"),
                vulnerable = Tiene("vulnerable"),
                viral = Cargas("viral"),
                corrosion = Cargas("corrosion"),
                maldicion = Tiene("maldicion") ? 1 : 0,
            };
            // Perforado: −25 % de defensa física por carga; Electrocutado: −20 % a los 6 elementos
            int perf = Cargas("perforado");
            if (perf > 0) foreach (var t in new[] { "cortante", "perforante", "impacto" }) b.imperil[t] = 25 * perf;
            if (Tiene("electrocutado")) foreach (var t in new[] { "fuego", "hielo", "rayo", "toxina", "luz", "oscuridad" }) b.imperil[t] = 20;
            foreach (var r in enemigo.resistencias)
                if (r != null && !string.IsNullOrEmpty(r.tipo)) b.res[r.tipo.ToLowerInvariant()] = r.porcentaje;
            foreach (var a in enemigo.absorbe) if (!string.IsNullOrEmpty(a)) b.absorbe.Add(a.ToLowerInvariant());
            foreach (var a in absorbeTemporal) if (!b.absorbe.Contains(a)) b.absorbe.Add(a);
            return b;
        }
    }

    /// <summary>Un sabotaje boca abajo: qué carta es, quién lo puso y, para el Cebo, qué elemento.</summary>
    /// <summary>Lo que el bicho anuncia que hará al terminar el turno del jugador.</summary>
    public enum Intencion { Atacar, GolpeFuerte, Protegerse, Endurecerse, Curarse }

    public sealed class SabotajeColocado
    {
        public CartaSO carta;
        public int puestoPor;
        public string elemento;
    }
}
