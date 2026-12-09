using System.Collections.Generic;

namespace RiftDeck.Combate.Motor
{
    /// <summary>Parámetros de la fórmula (datos/formula.json → parametros). Los valores por defecto son las decisiones C1–C12.</summary>
    public sealed class ParametrosDano
    {
        public double reaccion = 1.5;
        public double cadenaPaso = 0.1, cadenaElemental = 0.2, cadenaTope = 2;
        public double resMin = -150;
        public double ampTope = 4;
        public double dMin = 0.1, dMax = 3;
        public double topeJefe = 0.4;
        public bool topeJefeActivo = true;
        /// <summary>C1: true = D sumado (decidido), false = multiplicado.</summary>
        public bool dSumado = true;
        /// <summary>C3: un golpe INMUNE deja marca.</summary>
        public bool c3 = true;
        /// <summary>C4: quitar defensas antes del golpe.</summary>
        public bool c4Antes = true;
        /// <summary>C6: un golpe absorbido corta la cadena.</summary>
        public bool c6 = true;
        /// <summary>C10: true = promedio de los bonos de Amplificar, false = el mayor.</summary>
        public bool c10Promedio = true;
        /// <summary>C12: true = dentro de una carta se promedia, false = se combina.</summary>
        public bool c12Promedio = true;
        // estados
        public double defensaMayor = -0.5, vulnerable = 0.25, viral = 0.5;
        public double corrosion = 25, enfermedad = 10;

        public ParametrosDano Clonar() => (ParametrosDano)MemberwiseClone();
    }

    /// <summary>El bicho tal como lo ve el motor. El motor lo modifica (vida, defensas quitadas).</summary>
    public sealed class BichoDano
    {
        public string nombre = "Bicho";
        public int vidaMax = 100;
        public int vida = 100;
        public bool jefe;
        /// <summary>Resistencia en % por elemento, físico o compuesto (100 = inmune, −50 = débil).</summary>
        public Dictionary<string, double> res = new Dictionary<string, double>();
        public List<string> absorbe = new List<string>();
        /// <summary>Espíritu (SPR) en %: reduce los hechizos (C11).</summary>
        public double espiritu;
        /// <summary>Imperil activo por elemento (el más fuerte), en %.</summary>
        public Dictionary<string, double> imperil = new Dictionary<string, double>();
        public bool escudo;
        public int barrera;
        public bool defensaMayor, vulnerable;
        public int viral, corrosion, enfermedad;
        /// <summary>Maldición: −10 % a todas sus resistencias (como una carga de Enfermedad).</summary>
        public int maldicion;

        public BichoDano Clonar()
        {
            var b = (BichoDano)MemberwiseClone();
            b.res = new Dictionary<string, double>(res);
            b.absorbe = new List<string>(absorbe);
            b.imperil = new Dictionary<string, double>(imperil);
            return b;
        }
    }

    /// <summary>Bonos del jugador que juega.</summary>
    public sealed class JugadorDano
    {
        /// <summary>Buff activo de Amplificar por tipo, en % (solo cuenta el mayor).</summary>
        public Dictionary<string, double> amplificar = new Dictionary<string, double>();
        /// <summary>Σ de los "campos" en % (tríos, Filo, Especialista…).</summary>
        public double campos;
        /// <summary>% extra a A cuando el golpe pega en una debilidad (R &gt; 1): aumento Especialista.</summary>
        public double contraDebil;
        /// <summary>Elemento de Imbuir ("" = ninguno). Solo lo heredan las cartas físicas (F6).</summary>
        public string imbuir = "";
        /// <summary>Físico imbuido ("" = todos los físicos, como en F6). Solo esas cartas heredan el elemento.</summary>
        public string imbuirFisico = "";
        /// <summary>Si una carta física puede absorber la marca y quedar imbuida (1 vez por turno).</summary>
        public bool puedeImbuir;
    }

    /// <summary>Una carta en la zona.</summary>
    public sealed class CartaDano
    {
        public string nombre;
        public double valorBase;
        /// <summary>Tipo físico ("" si es hechizo).</summary>
        public string fisico = "";
        public List<string> elementos = new List<string>();
        /// <summary>Enlazada con la siguiente (fusión).</summary>
        public bool enlazar;
        public bool critico;
        /// <summary>Ráfaga: no suma eslabón ni rompe la cadena (§6.1).</summary>
        public bool rafaga;
        /// <summary>Referencia libre para quien llama (la CardView, por ejemplo).</summary>
        public object origen;
    }

    /// <summary>Lo que dura entre jugadas de un mismo turno: la cadena y la marca.</summary>
    public sealed class EstadoCadena
    {
        public double C = 1;
        public bool hayAnterior;
        public string prevElem;
        public string marca;
        /// <summary>Eslabones del turno (para Rompecadenas y el bono de estilo).</summary>
        public int eslabones;

        public void Reiniciar() { C = 1; hayAnterior = false; prevElem = null; marca = null; eslabones = 0; }
        public EstadoCadena Clonar() => (EstadoCadena)MemberwiseClone();
    }

    public struct Factores
    {
        public double B, C, F, R, X, A, D, K;
    }

    /// <summary>Un golpe resuelto, en el orden en que se anima.</summary>
    public sealed class Golpe
    {
        public string titulo;
        public bool fusion, dot;
        public List<CartaDano> cartas = new List<CartaDano>();
        /// <summary>Elementos del golpe (E), con los compuestos ya resueltos.</summary>
        public List<string> elementos = new List<string>();
        /// <summary>Compuesto que salió (por reacción o fusión), o null.</summary>
        public string compuesto;
        public bool reacciona;
        public bool cura, bloqueado, inmune;
        /// <summary>Positivo = daño, negativo = curación.</summary>
        public int valor;
        public double bruto;
        public Factores factores;
        public List<string> defensasQuitadas = new List<string>();
        public List<string> pasos = new List<string>();
        public int vidaDespues;
        /// <summary>Elemento principal (el primero), para el color del golpe.</summary>
        public string principal;
        public string fisico;
        /// <summary>Si este golpe imbuyó: qué físico y con qué elemento (null = no).</summary>
        public string imbuyeFisico, imbuyeElemento;
    }

    public sealed class ResultadoJugada
    {
        public readonly List<Golpe> golpes = new List<Golpe>();
        public int dano, curacion;
        public int Total => dano - curacion;
        public int vidaFinal, vidaMax;
        /// <summary>Compuestos cuyo efecto hay que aplicar (sin los absorbidos ni los bloqueados).</summary>
        public readonly List<string> efectos = new List<string>();
        public string Texto => string.Join("\n", Lineas());

        IEnumerable<string> Lineas()
        {
            foreach (var g in golpes)
            {
                yield return g.titulo + (g.cura ? $": cura {-g.valor}" : $": {g.valor}");
                foreach (var p in g.pasos) yield return "  " + p;
            }
        }
    }
}
